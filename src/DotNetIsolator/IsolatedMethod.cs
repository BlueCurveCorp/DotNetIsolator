using MessagePack;

namespace DotNetIsolator;

public class IsolatedMethod
{
    private readonly IsolatedRuntime runtimeInstance;
    private readonly int monoMethodPtr;

    public string Name { get; }

    internal IsolatedMethod(IsolatedRuntime runtimeInstance, string name, int monoMethodPtr)
    {
        this.Name = name;
        this.runtimeInstance = runtimeInstance;
        this.monoMethodPtr = monoMethodPtr;
    }

    public TRes Invoke<TRes>(IsolatedObject? instance)
        => this.runtimeInstance.InvokeDotNetMethod<TRes>(this.monoMethodPtr, instance, Span<int>.Empty);

    public TRes Invoke<T0, TRes>(IsolatedObject? instance, T0 param0)
    {
        // Ideally we'd serialize directly into guest memory but that probably involves implementing
        // an IBufferWriter<byte> that knows how to allocate chunks of guest memory
        // We might also want to special-case some basic known parameter types and skip MessagePack
        // for them, instead using ShadowStack and the raw bytes
        Span<int> argAddresses = stackalloc int[1];
        argAddresses[0] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param0));

        try
        {
            return this.runtimeInstance.InvokeDotNetMethod<TRes>(this.monoMethodPtr, instance, argAddresses);
        }
        finally
        {
            this.runtimeInstance.Free(argAddresses[0]);
        }
    }

    public TRes Invoke<T0, T1, TRes>(IsolatedObject? instance, T0 param0, T1 param1)
    {
        Span<int> argAddresses = stackalloc int[2];
        argAddresses[0] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param0));
        argAddresses[1] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param1));

        try
        {
            return this.runtimeInstance.InvokeDotNetMethod<TRes>(this.monoMethodPtr, instance, argAddresses);
        }
        finally
        {
            this.runtimeInstance.Free(argAddresses[0]);
            this.runtimeInstance.Free(argAddresses[1]);
        }
    }

    public TRes Invoke<T0, T1, T2, TRes>(IsolatedObject? instance, T0 param0, T1 param1, T2 param2)
    {
        Span<int> argAddresses = stackalloc int[3];
        argAddresses[0] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param0));
        argAddresses[1] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param1));
        argAddresses[2] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param2));

        try
        {
            return this.runtimeInstance.InvokeDotNetMethod<TRes>(this.monoMethodPtr, instance, argAddresses);
        }
        finally
        {
            this.runtimeInstance.Free(argAddresses[0]);
            this.runtimeInstance.Free(argAddresses[1]);
            this.runtimeInstance.Free(argAddresses[2]);
        }
    }

    public TRes Invoke<T0, T1, T2, T3, TRes>(IsolatedObject? instance, T0 param0, T1 param1, T2 param2, T3 param3)
    {
        Span<int> argAddresses = stackalloc int[4];
        argAddresses[0] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param0));
        argAddresses[1] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param1));
        argAddresses[2] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param2));
        argAddresses[3] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param3));

        try
        {
            return this.runtimeInstance.InvokeDotNetMethod<TRes>(this.monoMethodPtr, instance, argAddresses);
        }
        finally
        {
            this.runtimeInstance.Free(argAddresses[0]);
            this.runtimeInstance.Free(argAddresses[1]);
            this.runtimeInstance.Free(argAddresses[2]);
            this.runtimeInstance.Free(argAddresses[3]);
        }
    }

    public TRes Invoke<T0, T1, T2, T3, T4, TRes>(IsolatedObject? instance, T0 param0, T1 param1, T2 param2, T3 param3, T4 param4)
    {
        Span<int> argAddresses = stackalloc int[5];
        argAddresses[0] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param0));
        argAddresses[1] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param1));
        argAddresses[2] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param2));
        argAddresses[3] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param3));
        argAddresses[4] = this.runtimeInstance.CopyValueLengthPrefixed(
            MessagePackSerializer.Typeless.Serialize(param4));

        try
        {
            return this.runtimeInstance.InvokeDotNetMethod<TRes>(this.monoMethodPtr, instance, argAddresses);
        }
        finally
        {
            this.runtimeInstance.Free(argAddresses[0]);
            this.runtimeInstance.Free(argAddresses[1]);
            this.runtimeInstance.Free(argAddresses[2]);
            this.runtimeInstance.Free(argAddresses[3]);
            this.runtimeInstance.Free(argAddresses[4]);
        }
    }

    public void InvokeVoid(IsolatedObject? instance)
        => this.Invoke<object>(instance);

    public void InvokeVoid<T0>(IsolatedObject? instance, T0 param0)
        => this.Invoke<T0, object>(instance, param0);

    public void InvokeVoid<T0, T1>(IsolatedObject? instance, T0 param0, T1 param1)
        => this.Invoke<T0, T1, object>(instance, param0, param1);

    public void InvokeVoid<T0, T1, T2>(IsolatedObject? instance, T0 param0, T1 param1, T2 param2)
        => this.Invoke<T0, T1, T2, object>(instance, param0, param1, param2);

    public void InvokeVoid<T0, T1, T2, T3>(IsolatedObject? instance, T0 param0, T1 param1, T2 param2, T3 param3)
        => this.Invoke<T0, T1, T2, T3, object>(instance, param0, param1, param2, param3);

    public void InvokeVoid<T0, T1, T2, T3, T4>(IsolatedObject? instance, T0 param0, T1 param1, T2 param2, T3 param3, T4 param4)
        => this.Invoke<T0, T1, T2, T3, T4, object>(instance, param0, param1, param2, param3, param4);
}
