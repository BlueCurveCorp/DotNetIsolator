using Xunit;

namespace DotNetIsolator.Test;

public class LifecycleTest
{
    [Fact]
    public void CanDisposeRuntime()
    {
        using var host = new IsolatedRuntimeHost();
        var runtime = new IsolatedRuntime(host);
        runtime.Dispose();
    }

    [Fact]
    public void CanDisposeRuntimeMultipleTimes()
    {
        using var host = new IsolatedRuntimeHost();
        var runtime = new IsolatedRuntime(host);
        runtime.Dispose();
        runtime.Dispose();
    }

    [Fact]
    public void CanDisposeObject()
    {
        using var runtime = new IsolatedRuntime(SharedHost.Instance);
        var obj = runtime.CreateObject<LifecycleTest>();
        obj.Dispose();
    }

    [Fact]
    public void CanDisposeObjectMultipleTimes()
    {
        using var runtime = new IsolatedRuntime(SharedHost.Instance);
        var obj = runtime.CreateObject<LifecycleTest>();
        obj.Dispose();
        obj.Dispose();
    }

    [Fact]
    public void UsingBlockDisposesObject()
    {
        using var runtime = new IsolatedRuntime(SharedHost.Instance);
        using var obj = runtime.CreateObject<LifecycleTest>();
        Assert.NotNull(obj);
    }

    [Fact]
    public void FinalizerDoesNotThrow()
    {
        using var runtime = new IsolatedRuntime(SharedHost.Instance);
        CreateTransientObject(runtime);
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    private static void CreateTransientObject(IsolatedRuntime runtime)
    {
        _ = runtime.CreateObject<LifecycleTest>();
    }
}
