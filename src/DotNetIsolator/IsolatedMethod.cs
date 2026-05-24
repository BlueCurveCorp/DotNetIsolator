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
        => InvokeCore<TRes>(instance, [param0]);

    public TRes Invoke<T0, T1, TRes>(IsolatedObject? instance, T0 param0, T1 param1)
        => InvokeCore<TRes>(instance, [param0, param1]);

    public TRes Invoke<T0, T1, T2, TRes>(IsolatedObject? instance, T0 param0, T1 param1, T2 param2)
        => InvokeCore<TRes>(instance, [param0, param1, param2]);

    public TRes Invoke<T0, T1, T2, T3, TRes>(IsolatedObject? instance, T0 param0, T1 param1, T2 param2, T3 param3)
        => InvokeCore<TRes>(instance, [param0, param1, param2, param3]);

    public TRes Invoke<T0, T1, T2, T3, T4, TRes>(IsolatedObject? instance, T0 param0, T1 param1, T2 param2, T3 param3, T4 param4)
        => InvokeCore<TRes>(instance, [param0, param1, param2, param3, param4]);

    private TRes InvokeCore<TRes>(IsolatedObject? instance, ReadOnlySpan<object?> args)
    {
        Span<int> argAddresses = stackalloc int[args.Length];
        for (var i = 0; i < args.Length; i++)
        {
            argAddresses[i] = this.runtimeInstance.CopyValueLengthPrefixed(
                MessagePackSerializer.Typeless.Serialize(args[i]));
        }

        try
        {
            return this.runtimeInstance.InvokeDotNetMethod<TRes>(this.monoMethodPtr, instance, argAddresses);
        }
        finally
        {
            for (var i = 0; i < args.Length; i++)
            {
                this.runtimeInstance.Free(argAddresses[i]);
            }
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
