using System.Globalization;
using System.Text;

using Xunit;

namespace DotNetIsolator.Test;

public class MethodInvocationTest : IDisposable
{
    private readonly IsolatedRuntime _runtime;

    public MethodInvocationTest()
    {
        this._runtime = new IsolatedRuntime(SharedHost.Instance);
    }

    [Fact]
    public void CanInvokePrivateParameterlessVoidMethod()
        => this._runtime.CreateObject<TestClass>().InvokeVoid("PrivateVoidMethod");

    [Fact]
    public void CanInvokeParameterlessIntMethod()
        => Assert.Equal(123, this._runtime.CreateObject<TestClass>().Invoke<int>(nameof(TestClass.IntMethod)));

    [Fact]
    public void CanInvokeParameterlessStringMethod()
        => Assert.Equal("Hello", this._runtime.CreateObject<TestClass>().Invoke<string>(nameof(TestClass.StringMethod)));

    [Fact]
    public void CanInvokeIntParamMethod()
        => Assert.Equal(246, this._runtime.CreateObject<TestClass>()
            .Invoke<int, int>(nameof(TestClass.IntParamMethod), 123));

    [Fact]
    public void CanInvokeBoolParamMethod()
    {
        var obj = this._runtime.CreateObject<TestClass>();
        Assert.True(obj.Invoke<bool, bool>(nameof(TestClass.BoolParamMethod), true));
        Assert.False(obj.Invoke<bool, bool>(nameof(TestClass.BoolParamMethod), false));
    }

    [Fact]
    public void CanInvokeStringParamMethod()
        => Assert.Equal("HELLO WORLD", this._runtime.CreateObject<TestClass>()
            .Invoke<string, string>(nameof(TestClass.StringParamMethod), "Hello world"));

    [Fact]
    public void CanInvokeComplexParamMethod()
    {
        var paramValue = TestClass.MyComplexObject.CreateTestValue();
        var target = this._runtime.CreateObject<TestClass>();
        var returnValue = target.Invoke<TestClass.MyComplexObject, string>(nameof(TestClass.ComplexParamMethod), paramValue);
        Assert.Equal(paramValue.ToString().Replace("\r\n", "\n"), returnValue);
    }

    [Fact]
    public void CanReturnComplexType()
    {
        var returnValue = this._runtime.CreateObject<TestClass>()
            .Invoke<TestClass.MyComplexObject>(nameof(TestClass.ComplexMethod));
        var expectedReturnValueToString = TestClass.MyComplexObject.CreateTestValue().ToString();
        Assert.Equal(expectedReturnValueToString, returnValue!.ToString());
    }

    [Fact]
    public void CanInvokeMultipleParamsMethod()
        => Assert.Equal("[a=123][b=True][c=Hello]", this._runtime.CreateObject<TestClass>()
            .Invoke<int, bool, string, string>(nameof(TestClass.SimpleParamsMethod), 123, true, "Hello"));

    [Fact]
    public void CanInvokeWithFourParameters()
        => Assert.Equal(10, this._runtime.CreateObject<TestClass>()
            .Invoke<int, int, int, int, int>(nameof(TestClass.FourParamMethod), 1, 2, 3, 4));

    [Fact]
    public void CanInvokeWithFiveParameters()
        => Assert.Equal(15, this._runtime.CreateObject<TestClass>()
            .Invoke<int, int, int, int, int, int>(nameof(TestClass.FiveParamMethod), 1, 2, 3, 4, 5));

    [Fact]
    public void CanGetMethodWithExplicitArgCount()
        => Assert.Equal(0, this._runtime.GetMethod(typeof(TestClass), nameof(TestClass.IntMethod), 0)
            .Invoke<int>(this._runtime.CreateObject<TestClass>()));

    [Fact]
    public void GuestExceptionsSurfaceInHost()
    {
        var obj = this._runtime.CreateObject<TestClass>();

        var ex = Assert.Throws<IsolatedException>(() => obj.InvokeVoid(nameof(TestClass.ThrowException)));
        Assert.Contains("System.InvalidTimeZoneException: This is a guest exception", ex.ToString());
        Assert.Contains($"at {typeof(TestClass).FullName!.Replace('+', '.')}.ThrowException()", ex.ToString());
    }

    [Fact]
    public void ThrowsIfAssemblyNotFound()
    {
        var ex = Assert.Throws<IsolatedException>(() => this._runtime.GetMethod("FakeAssembly", "SomeNamespace", "SomeDeclaringType", "SomeTypeName", "SomeMethodName"));
        Assert.Equal("Could not find method [FakeAssembly]SomeNamespace.SomeDeclaringType/SomeTypeName::SomeMethodName because the assembly FakeAssembly could not be found.", ex.Message);
    }

    [Fact]
    public void ThrowsIfTypeNotFound()
    {
        var assemblyName = typeof(TestClass).Assembly.GetName().Name!;
        var @namespace = typeof(TestClass).Namespace;
        var declaringTypeName = typeof(TestClass).DeclaringType!.Name;
        var typeName = typeof(TestClass).Name + "_fake";
        var methodName = nameof(TestClass.IntMethod);
        var ex = Assert.Throws<IsolatedException>(() => this._runtime.GetMethod(assemblyName, @namespace, declaringTypeName, typeName, methodName));
        Assert.Equal($"Could not find method [{assemblyName}]{@namespace}.{declaringTypeName}/{typeName}::{methodName} because the type {declaringTypeName}/{typeName} could not be found in the assembly.", ex.Message);
    }

    [Fact]
    public void ThrowsIfMethodNotFound()
    {
        var assemblyName = typeof(TestClass).Assembly.GetName().Name!;
        var @namespace = typeof(TestClass).Namespace;
        var declaringTypeName = typeof(TestClass).DeclaringType!.Name;
        var typeName = typeof(TestClass).Name;
        var methodName = nameof(TestClass.IntMethod) + "_fake";
        var ex = Assert.Throws<IsolatedException>(() => this._runtime.GetMethod(assemblyName, @namespace, declaringTypeName, typeName, methodName));
        Assert.Equal($"Could not find method [{assemblyName}]{@namespace}.{declaringTypeName}/{typeName}::{methodName} because the method {methodName} could not be found in the type, or it did not have the correct number of parameters.", ex.Message);
    }

    // Test: intentionally passing wrong number of params or wrong types
    // Test: polymorphism - passing a subclass of what the fn declares, or saying the return type is more general than what the fn declares
    // Test: invoking virtual methods that are overridden on your target object type

    public void Dispose()
    {
        this._runtime.Dispose();
    }

    private class TestClass
    {
        private void PrivateVoidMethod()
        {
        }

        public int IntMethod()
            => 123;

        public string StringMethod()
            => "Hello";

        public MyComplexObject ComplexMethod()
            => MyComplexObject.CreateTestValue();

        public int IntParamMethod(int val)
            => val * 2;

        public bool BoolParamMethod(bool val)
            => val;

        public string StringParamMethod(string val)
            => val.ToUpperInvariant();

        public string ComplexParamMethod(MyComplexObject val)
            => val.ToString()!;

        public string SimpleParamsMethod(int a, bool b, string c)
            => $"[a={a}][b={b}][c={c}]";

        public int FourParamMethod(int a, int b, int c, int d)
            => a + b + c + d;

        public int FiveParamMethod(int a, int b, int c, int d, int e)
            => a + b + c + d + e;

        public void ThrowException()
            => throw new InvalidTimeZoneException("This is a guest exception");

        public class MyComplexObject
        {
            private string? _privateField;
            public int PublicIntProp { get; set; }
            public IDictionary<string, object>? PublicDictionaryProp { get; set; }

            public static MyComplexObject CreateTestValue()
            {
                var result = new MyComplexObject
                {
                    PublicIntProp = 123,
                    PublicDictionaryProp = new Dictionary<string, object>
                    {
                        { "key1", "Value 1" },
                        { "key2", true },
                        { "key3", new DateTime(2023, 3, 15) },
                    }
                };
                result.SetPrivateField("This is private");
                return result;
            }

            public void SetPrivateField(string value)
            {
                this._privateField = value;
            }

            public override string ToString()
            {
                var sb = new StringBuilder();
                _ = sb.AppendLine($"{nameof(this._privateField)}: {this._privateField}");
                _ = sb.AppendLine($"{nameof(this.PublicIntProp)}: {this.PublicIntProp}");
                if (this.PublicDictionaryProp is not null)
                {
                    foreach (var kvp in this.PublicDictionaryProp)
                    {
                        _ = sb.AppendLine($"{nameof(this.PublicDictionaryProp)}[{kvp.Key}]: {(kvp.Value is IFormattable formattable ? formattable.ToString(null, CultureInfo.InvariantCulture) : kvp.Value)}");
                    }
                }
                return sb.ToString();
            }
        }
    }
}
