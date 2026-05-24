namespace DotNetIsolator;

public class IsolatedObject : IDisposable
{
    private readonly IsolatedRuntime _runtimeInstance;
    private readonly string assemblyName;
    private readonly string? @namespace;
    private readonly string? declaringTypeName;
    private readonly string _typeName;

    internal IsolatedObject(IsolatedRuntime runtimeInstance, int gcHandle, string assemblyName, string? @namespace, string? declaringTypeName, string typeName)
    {
        this._runtimeInstance = runtimeInstance;
        this.GuestGCHandle = gcHandle;
        this.assemblyName = assemblyName;
        this.@namespace = @namespace;
        this.declaringTypeName = declaringTypeName;
        this._typeName = typeName;
    }

    internal int GuestGCHandle { get; private set; }

    public IsolatedMethod FindMethod(string methodName, int numArgs = -1)
    {
        if (this.GuestGCHandle == 0)
        {
            throw new InvalidOperationException("Cannot look up instance method because the object has already been released.");
        }

        return this._runtimeInstance.GetMethod(this.assemblyName, this.@namespace, this.declaringTypeName, this._typeName, methodName);
    }

    public TRes Invoke<TRes>(string methodName)
        => this.FindMethod(methodName, 0).Invoke<TRes>(this);

    public TRes Invoke<T0, TRes>(string methodName, T0 param0)
        => this.FindMethod(methodName, 1).Invoke<T0, TRes>(this, param0);

    public TRes Invoke<T0, T1, TRes>(string methodName, T0 param0, T1 param1)
        => this.FindMethod(methodName, 2).Invoke<T0, T1, TRes>(this, param0, param1);

    public TRes Invoke<T0, T1, T2, TRes>(string methodName, T0 param0, T1 param1, T2 param2)
        => this.FindMethod(methodName, 3).Invoke<T0, T1, T2, TRes>(this, param0, param1, param2);

    public TRes Invoke<T0, T1, T2, T3, TRes>(string methodName, T0 param0, T1 param1, T2 param2, T3 param3)
        => this.FindMethod(methodName, 4).Invoke<T0, T1, T2, T3, TRes>(this, param0, param1, param2, param3);

    public TRes Invoke<T0, T1, T2, T3, T4, TRes>(string methodName, T0 param0, T1 param1, T2 param2, T3 param3, T4 param4)
        => this.FindMethod(methodName, 5).Invoke<T0, T1, T2, T3, T4, TRes>(this, param0, param1, param2, param3, param4);

    public void InvokeVoid(string methodName)
        => this.FindMethod(methodName, 0).InvokeVoid(this);

    public void InvokeVoid<T0>(string methodName, T0 param0)
        => this.FindMethod(methodName, 1).InvokeVoid(this, param0);

    public void InvokeVoid<T0, T1>(string methodName, T0 param0, T1 param1)
        => this.FindMethod(methodName, 2).InvokeVoid(this, param0, param1);

    public void InvokeVoid<T0, T1, T2>(string methodName, T0 param0, T1 param1, T2 param2)
        => this.FindMethod(methodName, 3).InvokeVoid(this, param0, param1, param2);

    public void InvokeVoid<T0, T1, T2, T3>(string methodName, T0 param0, T1 param1, T2 param2, T3 param3)
        => this.FindMethod(methodName, 4).InvokeVoid(this, param0, param1, param2, param3);

    public void InvokeVoid<T0, T1, T2, T3, T4>(string methodName, T0 param0, T1 param1, T2 param2, T3 param3, T4 param4)
        => this.FindMethod(methodName, 5).InvokeVoid(this, param0, param1, param2, param3, param4);

    public void ReleaseGCHandle()
    {
        if (this.GuestGCHandle != 0)
        {
            this._runtimeInstance.ReleaseGCHandle(this.GuestGCHandle);
            this.GuestGCHandle = 0;
        }
    }

    public void Dispose()
    {
        this.ReleaseGCHandle();
        GC.SuppressFinalize(this);
    }

    ~IsolatedObject()
    {
        this.ReleaseGCHandle();
    }
}
