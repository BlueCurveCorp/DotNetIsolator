using Xunit;

namespace DotNetIsolator.Test;

public class AdvancedInvocationTest : IDisposable
{
    private readonly IsolatedRuntime _runtime;

    public AdvancedInvocationTest()
    {
        this._runtime = new IsolatedRuntime(SharedHost.Instance);
    }

    [Fact]
    public void CanInvokeWithFourParameters()
    {
        Assert.Equal("a=1 b=2 c=3 d=4", this._runtime.CreateObject<Methods>()
            .Invoke<int, int, int, int, string>(nameof(Methods.FourParams), 1, 2, 3, 4));
    }

    [Fact]
    public void CanInvokeWithFiveParameters()
    {
        Assert.Equal("a=1 b=2 c=3 d=4 e=5", this._runtime.CreateObject<Methods>()
            .Invoke<int, int, int, int, int, string>(nameof(Methods.FiveParams), 1, 2, 3, 4, 5));
    }

    [Fact]
    public void CanGetMethodWithExplicitArgCount()
    {
        var method = this._runtime.GetMethod(typeof(Methods), nameof(Methods.Method), 0);
        var obj = this._runtime.CreateObject<Methods>();
        Assert.Equal(0, method.Invoke<int>(obj));
    }

    [Fact]
    public void CanResolveMethodByArgCount()
    {
        var method = this._runtime.GetMethod(typeof(Methods), nameof(Methods.Add));
        var obj = this._runtime.CreateObject<Methods>();
        Assert.Equal(3, method.Invoke<int, int, int>(obj, 1, 2));
    }

    [Fact]
    public void CreateObjectGenericInfersNamespace()
    {
        using var runtime = new IsolatedRuntime(SharedHost.Instance);
        var obj = runtime.CreateObject<Methods>();
        Assert.NotNull(obj);
        Assert.Equal(42, obj.Invoke<int>(nameof(Methods.GetAnswer)));
    }

    [Fact]
    public void CanInvokeStaticMethodThroughType()
    {
        var result = this._runtime.GetMethod(typeof(StaticMethods), nameof(StaticMethods.StaticAdd))
            .Invoke<int, int, int>(null, 3, 4);
        Assert.Equal(7, result);
    }

    [Fact]
    public void CanCallMethodWithMixedParameterTypes()
    {
        Assert.Equal("True-42-Hello", this._runtime.CreateObject<Methods>()
            .Invoke<bool, int, string, string>(nameof(Methods.MixedParams), true, 42, "Hello"));
    }

    [Fact]
    public void CanInvokeOverloadedMethod()
    {
        var obj = this._runtime.CreateObject<Methods>();
        Assert.Equal("int:5", obj.Invoke<int, string>(nameof(Methods.Overloaded), 5));
        Assert.Equal("string:hi", obj.Invoke<string, string>(nameof(Methods.Overloaded), "hi"));
    }

    public void Dispose()
    {
        this._runtime.Dispose();
    }

    private class Methods
    {
        public int GetAnswer() => 42;

        public string FourParams(int a, int b, int c, int d)
            => $"a={a} b={b} c={c} d={d}";

        public string FiveParams(int a, int b, int c, int d, int e)
            => $"a={a} b={b} c={c} d={d} e={e}";

        public int Method() => 0;
        public int Method(int x) => x;

        public int Add(int a, int b) => a + b;

        public string MixedParams(bool b, int i, string s)
            => $"{b}-{i}-{s}";

        public string Overloaded(int val) => $"int:{val}";
        public string Overloaded(string val) => $"string:{val}";
    }

    private static class StaticMethods
    {
        public static int StaticAdd(int a, int b) => a + b;
    }
}
