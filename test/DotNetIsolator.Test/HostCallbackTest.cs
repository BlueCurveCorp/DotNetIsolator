using DotNetIsolator.Guest;

using Xunit;

namespace DotNetIsolator.Test;

public class HostCallbackTest : IDisposable
{
    private readonly IsolatedRuntime _runtime;

    public HostCallbackTest()
    {
        this._runtime = new IsolatedRuntime(SharedHost.Instance);
    }

    [Fact]
    public void CanCallParameterlessVoidMethod()
    {
        var receivedCall = false;
        this._runtime.RegisterCallback("name", () => receivedCall = true);
        this._runtime.Invoke(() => DotNetIsolatorHost.Invoke("name"));
        Assert.True(receivedCall);
    }

    [Fact]
    public void CanSupplyParams()
    {
        Person? receivedPerson = null;
        DateTime? receivedDate = null;
        this._runtime.RegisterCallback("name", (Person person, DateTime date) =>
        {
            receivedPerson = person;
            receivedDate = date;
        });

        var suppliedPerson = new Person { Name = "Bert", Age = 123 };
        var suppliedDate = DateTime.Now;
        this._runtime.Invoke(() => DotNetIsolatorHost.Invoke("name", suppliedPerson, suppliedDate));

        Assert.Equal(suppliedPerson.Name, receivedPerson!.Name);
        Assert.Equal(suppliedPerson.Age, receivedPerson!.Age);
        Assert.Equal(suppliedDate.ToUniversalTime(), receivedDate!.Value.ToUniversalTime());

        // It was serialized across both hops, so we have a new instance
        Assert.NotSame(suppliedPerson, receivedPerson);
    }

    [Fact]
    public void CanGetResult()
    {
        var suppliedPerson = new Person { Name = Guid.NewGuid().ToString(), Age = Random.Shared.Next() };

        this._runtime.RegisterCallback("name", () => suppliedPerson);
        var receivedPerson = this._runtime.Invoke(() => DotNetIsolatorHost.Invoke<Person>("name"));

        Assert.Equal(suppliedPerson.Name, receivedPerson!.Name);
        Assert.Equal(suppliedPerson.Age, receivedPerson!.Age);

        // It was serialized across both hops, so we have a new instance
        Assert.NotSame(suppliedPerson, receivedPerson);
    }

    [Fact]
    public void CanPerformRawCallWithoutSerialization()
    {
        // This is useful in AOT cases
        this._runtime.RegisterCallback("concat", (byte[] a, byte[] b) =>
        {
            return a.Concat(b).ToArray();
        });

        var params1 = new byte[] { 0x1, 0x2, 0x3, 0x4, };
        var params2 = new byte[] { 0x5, 0x6 };
        var result = this._runtime.Invoke(() => DotNetIsolatorHost.InvokeRaw("concat", params1, params2));
        Assert.Equal(new byte[] { 0x1, 0x2, 0x3, 0x4, 0x5, 0x6 }, result);
    }

    [Fact]
    public void GetErrorIfCallbackNameIsUnknown()
    {
        var message = this._runtime.Invoke(() =>
        {
            try
            {
                DotNetIsolatorHost.Invoke("UnknownCallbackName", 123, 456);
                throw new InvalidOperationException("Should not be reached");
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        });

        Assert.Contains("UnknownCallbackName", message);
    }

    [Fact]
    public void CanCatchExceptions()
    {
        this._runtime.RegisterCallback("willThrow", (Action)(() => throw new InvalidTimeZoneException("secret")));
        var message = this._runtime.Invoke(() =>
        {
            try
            {
                DotNetIsolatorHost.Invoke("willThrow");
                throw new InvalidOperationException("Should not be reached");
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        });

        Assert.Equal("Call to host failed: The call failed. See host console logs for details.", message);
        Assert.DoesNotContain("secret", message); // I know this is implied by the other assertion, but let's be really clear
    }

    public void Dispose()
    {
        this._runtime.Dispose();
    }

    private class Person
    {
        public string? Name { get; set; }
        public int Age { get; set; }
    }
}
