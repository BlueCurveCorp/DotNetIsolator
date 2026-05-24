using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;

using DotNetIsolator.Internal;

using MessagePack;
using MessagePack.Resolvers;

using Wasmtime;

namespace DotNetIsolator;

public class IsolatedRuntime : IDisposable
{
    private static readonly MessagePackSerializerOptions CallFromGuestResolverOptions =
        MessagePackSerializerOptions.Standard.WithResolver(
            CompositeResolver.Create(
                GeneratedResolver.Instance,
                ContractlessStandardResolverAllowPrivate.Instance));

    private readonly Store store;
    private readonly Instance instance;
    private readonly Memory memory;
    private readonly Func<int, int> malloc;
    private readonly Action<int> free;
    private readonly Func<int, int, int, int, int> instantiateDotNetClass;
    private readonly Func<int, int, int, int, int, int, int> lookupDotNetMethod;
    private readonly Func<int, int, int> deserializeAsDotNetObject;
    private readonly Action<int> invokeDotNetMethod;
    private readonly Action<int> releaseObject;
    private readonly ConcurrentDictionary<(string AssemblyName, string? Namespace, string TypeName, string MethodName, int NumArgs), IsolatedMethod> methodLookupCache = new();
    private readonly Dictionary<string, Delegate> registeredCallbacks = [];
    private bool isDisposed;

    public IsolatedRuntime(IsolatedRuntimeHost host)
    {
        var store = new Store(host.Engine);
        store.SetWasiConfiguration(host.WasiConfigurationOrDefault);
        store.SetData(this);

        this.store = store;
        this.instance = host.Linker.Instantiate(store, host.Module);
        this.memory = this.instance.GetMemory("memory") ?? throw new InvalidOperationException("Couldn't find memory 'memory'");
        this.malloc = this.instance.GetFunction<int, int>("malloc")
            ?? throw new InvalidOperationException("Missing required export 'malloc'");
        this.free = this.instance.GetAction<int>("free")
            ?? throw new InvalidOperationException("Missing required export 'free'");
        this.instantiateDotNetClass = this.instance.GetFunction<int, int, int, int, int>("dotnetisolator_instantiate_class")
            ?? throw new InvalidOperationException("Missing required export 'dotnetisolator_instantiate_class'");
        this.lookupDotNetMethod = this.instance.GetFunction<int, int, int, int, int, int, int>("dotnetisolator_lookup_method")
            ?? throw new InvalidOperationException("Missing required export 'dotnetisolator_lookup_method'");
        this.deserializeAsDotNetObject = this.instance.GetFunction<int, int, int>("dotnetisolator_deserialize_object")
            ?? throw new InvalidOperationException("Missing required export 'dotnetisolator_deserialize_object'");
        this.invokeDotNetMethod = this.instance.GetAction<int>("dotnetisolator_invoke_method")
            ?? throw new InvalidOperationException("Missing required export 'dotnetisolator_invoke_method'");
        this.releaseObject = this.instance.GetAction<int>("dotnetisolator_release_object")
            ?? throw new InvalidOperationException("Missing required export 'dotnetisolator_release_object'");

        this.ShadowStack = new ShadowStack(this.memory, this.malloc, this.free);

        // _start is already called in preinitialization, so we can skip it now
        // var startExport = _instance.GetAction("_start") ?? throw new InvalidOperationException("Couldn't find export '_start'");
        // startExport.Invoke();
    }

    internal static IsolatedRuntime FromStore(Store store)
    {
        var runtime = (IsolatedRuntime?)store.GetData();
        if (runtime is null)
        {
            throw new InvalidOperationException("Runtime was not set on the store");
        }

        return runtime;
    }

    internal ShadowStack ShadowStack { get; }

    public IsolatedObject CreateObject(string assemblyName, string? @namespace, string className)
        => this.CreateObject(assemblyName, @namespace, declaringTypeName: null, className);

    public IsolatedObject CreateObject(string assemblyName, string? @namespace, string? declaringTypeName, string className)
    {
        var errorMessageParam = this.ShadowStack.Push<int>();
        try
        {
            // All these CopyValue strings are freed inside the C code
            var monoClassName = declaringTypeName is null ? className : $"{declaringTypeName}/{className}";
            var gcHandle = this.instantiateDotNetClass(this.CopyValue(assemblyName), this.CopyValue(@namespace), this.CopyValue(monoClassName), errorMessageParam.Address);

            if (errorMessageParam.Value != 0)
            {
                var errorString = this.memory.ReadNullTerminatedString(errorMessageParam.Value);
                this.free(errorMessageParam.Value);
                throw new IsolatedException(errorString);
            }

            return new IsolatedObject(this, gcHandle, assemblyName, @namespace, declaringTypeName, className);
        }
        finally
        {
            errorMessageParam.Pop();
        }
    }

    public IsolatedObject CreateObject<T>()
        => this.CreateObject(typeof(T).Assembly.GetName().Name!, typeof(T).Namespace, typeof(T).DeclaringType?.Name, typeof(T).Name);

    public IsolatedObject CopyObject<T>(T value)
    {
        var serializedBytes = MessagePackSerializer.Typeless.Serialize(value);
        var serializedBytesAddress = this.CopyValueLengthPrefixed(serializedBytes);
        var errorMessageBuf = this.ShadowStack.Push<int>();
        try
        {
            var gcHandle = this.deserializeAsDotNetObject(serializedBytesAddress, errorMessageBuf.Address);

            if (errorMessageBuf.Value != 0)
            {
                var errorMessage = this.ReadDotNetString(errorMessageBuf.Value);
                throw new IsolatedException(errorMessage);
            }

            return new IsolatedObject(this, gcHandle, typeof(T).Assembly.GetName().Name!, typeof(T).Namespace, typeof(T).DeclaringType?.Name, typeof(T).Name);
        }
        finally
        {
            errorMessageBuf.Pop();
            this.Free(serializedBytesAddress);
        }
    }

    internal int CopyValue(string? value)
    {
        if (value is null)
        {
            return 0;
        }

        var valueUtf8Length = Encoding.UTF8.GetByteCount(value);
        var resultPtr = this.malloc(valueUtf8Length + 1);
        if (resultPtr == 0)
        {
            throw new InvalidOperationException($"malloc failed when trying to allocate {valueUtf8Length} bytes");
        }

        var destinationSpan = this.memory.GetSpan(resultPtr, valueUtf8Length);
        _ = Encoding.UTF8.GetBytes(value, destinationSpan);
        this.memory.WriteByte(resultPtr + valueUtf8Length, 0); // Null-terminated string
        return resultPtr;
    }

    internal int CopyValue<T>(ReadOnlySpan<T> value, bool addLengthPrefix) where T : unmanaged
    {
        var lengthPrefixSize = addLengthPrefix ? 4 : 0;
        var valueAsBytes = MemoryMarshal.AsBytes(value);
        var length = valueAsBytes.Length;
        var resultPtr = this.malloc(length + lengthPrefixSize);
        if (resultPtr == 0)
        {
            throw new InvalidOperationException($"malloc failed when trying to allocate {length + 4} bytes");
        }

        if (addLengthPrefix)
        {
            this.memory.WriteInt32(resultPtr, length);
        }

        var destinationSpan = this.memory.GetSpan(resultPtr + lengthPrefixSize, length);
        valueAsBytes.CopyTo(destinationSpan);
        return resultPtr;
    }

    internal int CopyValueLengthPrefixed(ReadOnlySpan<byte> value)
        => this.CopyValue(value, addLengthPrefix: true);

    public IsolatedMethod GetMethod(Type type, string methodName)
        => this.GetMethod(type.Assembly.GetName().Name!, type.Namespace, type.DeclaringType?.Name, type.Name, methodName);

    public IsolatedMethod GetMethod(Type type, string methodName, int numArgs)
        => this.GetMethod(type.Assembly.GetName().Name!, type.Namespace, type.DeclaringType?.Name, type.Name, methodName, numArgs);

    public IsolatedMethod GetMethod(string assemblyName, string? @namespace, string? declaringTypeName, string typeName, string methodName, int numArgs = -1)
    {
        // Consider a multilevel cache keyed first by type so that successive "GetMethod" calls on the same type
        // don't have to hash so many strings. Also handle lookup failures in a better way.
        return this.methodLookupCache.GetOrAdd((assemblyName, @namespace, typeName, methodName, numArgs), info =>
        {
            // All these CopyValue strings are freed inside the C code
            var monoClassName = declaringTypeName is null ? typeName : $"{declaringTypeName}/{typeName}";

            var errorMessageParam = this.ShadowStack.Push<int>();
            try
            {
                var methodPtr = this.lookupDotNetMethod(
                    this.CopyValue(info.AssemblyName),
                    this.CopyValue(info.Namespace),
                    this.CopyValue(monoClassName),
                    this.CopyValue(info.MethodName),
                    info.NumArgs,
                    errorMessageParam.Address);

                if (errorMessageParam.Value != 0)
                {
                    var errorString = this.memory.ReadNullTerminatedString(errorMessageParam.Value);
                    this.free(errorMessageParam.Value);
                    throw new IsolatedException(errorString);
                }

                return new IsolatedMethod(this, info.MethodName, methodPtr);
            }
            finally
            {
                errorMessageParam.Pop();
            }
        });
    }

    // Internal because you only need to call it via DotNetMethod
    internal TRes InvokeDotNetMethod<TRes>(int monoMethodPtr, IsolatedObject? instance, ReadOnlySpan<int> argAddresses)
    {
        // Prepare an Invocation struct within guest memory
        var len = Marshal.SizeOf<Invocation>();
        var wasmPtr = this.malloc(len); // Freed below
        try
        {
            var invocationStruct = this.memory.GetSpan(wasmPtr, len);
            ref var invocation = ref MemoryMarshal.AsRef<Invocation>(invocationStruct);
            invocation = new()
            {
                TargetGCHandle = instance is IsolatedObject o ? o.GuestGCHandle : 0,
                MethodPtr = monoMethodPtr,
                ArgsLengthPrefixedBuffers = this.CopyValue(argAddresses, addLengthPrefix: false), // Freed in C code
                ArgsLengthPrefixedBuffersLength = argAddresses.Length,
            };

            this.invokeDotNetMethod(wasmPtr);
            if (invocation.ResultException != 0)
            {
                var exceptionString = this.ReadDotNetString(invocation.ResultException);
                throw new IsolatedException(exceptionString);
            }

            if (invocation.ResultSerialized == 0)
            {
                return default!;
            }
            else
            {
                var resultBytes = this.memory
                    .GetSpan(invocation.ResultSerialized, invocation.ResultSerializedLength)
                    .ToArray();

                // Note that we don't deserialize using MessagePackSerializer.Typeless because we don't want the guest code
                // to be able to make the host instantiate arbitrary types. The host will only instantiate the types statically
                // defined by the type graph of TRes.
                var result = MessagePackSerializer.Deserialize<TRes>(resultBytes, ContractlessStandardResolverAllowPrivate.Options)!;

                this.ReleaseGCHandle(invocation.ResultSerializedGCHandle);
                return result;
            }
        }
        finally
        {
            this.free(wasmPtr);
        }
    }

    internal string? ReadDotNetString(int ptr)
    {
        if (ptr == 0)
        {
            return null;
        }

        // The source data is already a .NET string (length-prefixed UTF-16), but we want a string in
        // the host heap so we need to copy the bytes. The following is pretty direct but there might
        // be some marshalling method that does this even more succinctly.
        var stringLength = this.memory.ReadInt32(ptr + 8); // MonoString has an 8-byte header for the object type
        var stringUtf16Bytes = this.memory.GetSpan<byte>(ptr + 12, stringLength * 2);
        var stringChars = MemoryMarshal.Cast<byte, char>(stringUtf16Bytes);
        return new string(stringChars);
    }

    internal void ReleaseGCHandle(int guestGCHandle)
    {
        if (!this.isDisposed)
        {
            this.releaseObject(guestGCHandle);
        }
    }

    public void Dispose()
    {
        this.isDisposed = true;
        this.ShadowStack.Dispose();
        this.store.Dispose();
    }

    internal void Free(int malloced_ptr)
    {
        this.free(malloced_ptr);
    }

    public void Invoke(Action value)
    {
        // TODO: Find a way of not serializing value.Target if it doesn't contain any fields we care about serializing
        // This makes invoking static lambdas vastly faster. It's not clear to me why the target is nonnull in these cases anyway.
        var targetInGuest = value.Target is null ? null : this.CopyObject(value.Target);
        try
        {
            this.LookupDelegateMethod(value).InvokeVoid(targetInGuest);
        }
        finally
        {
            targetInGuest?.ReleaseGCHandle(); // TODO: Make this into a 'Dispose' call on IsolatedObject?
        }
    }

    public TRes Invoke<TRes>(Func<TRes> value)
    {
        // TODO: Find a way of not serializing value.Target if it doesn't contain any fields we care about serializing
        // This makes invoking static lambdas vastly faster. It's not clear to me why the target is nonnull in these cases anyway.
        var targetInGuest = value.Target is null ? null : this.CopyObject(value.Target);
        try
        {
            return this.LookupDelegateMethod(value).Invoke<TRes>(targetInGuest);
        }
        finally
        {
            targetInGuest?.ReleaseGCHandle(); // TODO: Make this into a 'Dispose' call on IsolatedObject?
        }
    }

    public void RegisterCallback(string name, Delegate callback)
        => this.registeredCallbacks.Add(name, callback);

    private IsolatedMethod LookupDelegateMethod(MulticastDelegate @delegate)
    {
        var method = @delegate.Method;
        var methodType = method.DeclaringType!;
        var wasmMethod = this.GetMethod(methodType.Assembly.GetName().Name!, methodType.Namespace, methodType.DeclaringType?.Name, methodType.Name, method.Name, -1);
        return wasmMethod;
    }

    internal int AcceptCallFromGuest(int invocationPtr, int invocationLength, int resultPtrPtr, int resultLengthPtr)
    {
        try
        {
            var invocationInfo = MessagePackSerializer.Deserialize<GuestToHostCall>(
                this.memory.GetSpan<byte>(invocationPtr, invocationLength).ToArray(),
                CallFromGuestResolverOptions);

            if (!this.registeredCallbacks.TryGetValue(invocationInfo.CallbackName, out var callback))
            {
                var errorString = Encoding.UTF8.GetBytes($"There is no registered callback with name '{invocationInfo.CallbackName}'");
                var errorStringPtr = this.CopyValue(errorString, false);
                this.memory.WriteInt32(resultPtrPtr, errorStringPtr);
                this.memory.WriteInt32(resultLengthPtr, errorString.Length);
                return 0;
            }

            var expectedParameterTypes = callback.Method.GetParameters();
            var deserializedArgs = new object?[expectedParameterTypes.Length];
            for (var i = 0; i < expectedParameterTypes.Length; i++)
            {
                if (invocationInfo.IsRawCall)
                {
                    // Assumes the parameter type is byte[]
                    deserializedArgs[i] = invocationInfo.Args![i]?.ToArray();
                }
                else
                {
                    deserializedArgs[i] = MessagePackSerializer.Deserialize(
                        expectedParameterTypes[i].ParameterType,
                        invocationInfo.Args[i],
                        CallFromGuestResolverOptions);
                }
            }

            var result = callback.DynamicInvoke(deserializedArgs);
            var resultBytes = result is null
                ? null
                : invocationInfo.IsRawCall
                    ? (byte[])result
                    : MessagePackSerializer.Serialize(
                        callback.Method.ReturnType,
                        result,
                        ContractlessStandardResolverAllowPrivate.Options);

            var resultPtr = resultBytes is null ? 0 : this.CopyValue(resultBytes, false);
            this.memory.WriteInt32(resultPtrPtr, resultPtr);
            this.memory.WriteInt32(resultLengthPtr, resultBytes is null ? 0 : resultBytes.Length);
            return 1; // Success
        }
        catch (Exception ex)
        {
            // We could supply the raw exception info to the guest, but since we consider the guest untrusted,
            // we don't want to expose arbitrary information about the host internals. Ideally this behavior would
            // vary based on whether this is a dev or prod scenario, but that's not a concept that exists natively
            // in .NET (whereas it does in ASP.NET Core).
            Console.Error.WriteLine(ex.ToString());
            var resultBytes = Encoding.UTF8.GetBytes("The call failed. See host console logs for details.");
            var resultPtr = this.CopyValue(resultBytes, false);
            this.memory.WriteInt32(resultPtrPtr, resultPtr);
            this.memory.WriteInt32(resultLengthPtr, resultBytes.Length);
            return 0; // Failure
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Invocation
    {
        public int TargetGCHandle;
        public int MethodPtr;
        public int ResultException;
        public int ResultSerialized;
        public int ResultSerializedLength;
        public int ResultSerializedGCHandle;
        public int ArgsLengthPrefixedBuffers;
        public int ArgsLengthPrefixedBuffersLength;
    }
}
