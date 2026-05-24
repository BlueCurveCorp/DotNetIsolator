using Wasmtime;

namespace DotNetIsolator;

public class IsolatedRuntimeHost : IDisposable
{
    private static readonly string modulePath;
    private static readonly string wasmBclDir;

    private WasiConfiguration? wasiConfiguration;
    private readonly List<AssemblyLoadCallback> _assemblyLoaders = [];

    static IsolatedRuntimeHost()
    {
        var hostBinariesDir = Path.Combine(
            AppContext.BaseDirectory,
            "IsolatedRuntimeHost");
        modulePath = Path.Combine(hostBinariesDir, "DotNetIsolator.WasmApp.wasm");
        wasmBclDir = Path.Combine(hostBinariesDir, "WasmAssemblies");
    }

    public IsolatedRuntimeHost()
    {
        this.Engine = new Engine();
        this.Linker = new Linker(this.Engine);
        this.Module = Module.FromFile(this.Engine, modulePath);

        this.Linker.DefineWasi();
        this.AddIsolatedImports();
        this._assemblyLoaders.Add(LoadAssemblyFromWasmBcl);
    }

    internal Engine Engine { get; }
    internal Linker Linker { get; }
    internal Module Module { get; }
    internal WasiConfiguration WasiConfigurationOrDefault
        => this.wasiConfiguration ?? new WasiConfiguration().WithInheritedStandardOutput();

    public IsolatedRuntimeHost WithWasiConfiguration(WasiConfiguration configuration)
    {
        if (configuration is null)
        {
            throw new ArgumentNullException(nameof(configuration));
        }

        if (this.wasiConfiguration is not null)
        {
            throw new InvalidOperationException($"{this.WithWasiConfiguration} can only be called once.");
        }

        this.wasiConfiguration = configuration;
        return this;
    }

    public IsolatedRuntimeHost WithAssemblyLoader(AssemblyLoadCallback callback)
    {
        if (callback is null)
        {
            throw new ArgumentNullException(nameof(callback));
        }

        this._assemblyLoaders.Add(callback);
        return this;
    }

    public IsolatedRuntimeHost WithBinDirectoryAssemblyLoader()
    {
        var binDir = Path.GetDirectoryName(typeof(IsolatedRuntimeHost).Assembly.Location)!;
        return this.WithDirectoryAssemblyLoader(binDir);
    }

    public IsolatedRuntimeHost WithDirectoryAssemblyLoader(string directoryPath)
    {
        return this.WithAssemblyLoader(assemblyName =>
        {
            var path = Path.Combine(directoryPath, $"{assemblyName}.dll");
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        });
    }

    public void Dispose()
    {
        this.Module.Dispose();
        this.Linker.Dispose();
        this.Engine.Dispose();
    }

    private static byte[]? LoadAssemblyFromWasmBcl(string assemblyName)
    {
        var path = Path.Combine(wasmBclDir, $"{assemblyName}.dll");
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    private void AddIsolatedImports()
    {
        this.Linker.DefineFunction("dotnetisolator", "request_assembly", (CallerFunc<int, int, int, int, int>)this.HandleRequestAssembly);
        this.Linker.DefineFunction("dotnetisolator", "call_host", (CallerFunc<int, int, int, int, int>)this.HandleCallHost);
    }

    private int HandleRequestAssembly(Caller caller, int assemblyNamePtr, int assemblyNameLen, int suppliedBytesPtr, int suppliedBytesLen)
    {
        var memory = caller.GetMemory("memory") ?? throw new InvalidOperationException("Caller lacks required export 'memory'");
        var assemblyName = memory.ReadString(assemblyNamePtr, assemblyNameLen);

        foreach (var loader in this._assemblyLoaders)
        {
            var assemblyBytes = loader(assemblyName);
            if (assemblyBytes is not null)
            {
                // No need to free this memory after as it's held permanently to represent the assembly
                var malloc = caller.GetFunction("malloc") ?? throw new InvalidOperationException("Caller lacks required export 'malloc'");
                var copiedAssemblyBytesPtr = CopyValue(
                    malloc.WrapFunc<int, int>()!,
                    memory,
                    assemblyBytes);
                memory.Write(suppliedBytesPtr, copiedAssemblyBytesPtr);
                memory.Write(suppliedBytesLen, assemblyBytes.Length);
                return 1;
            }
        }

        return 0;
    }

    private int HandleCallHost(Caller caller, int invocationPtr, int invocationLength, int resultPtrPtr, int resultLengthPtr)
    {
        var runtime = IsolatedRuntime.FromStore(caller.Store);
        return runtime.AcceptCallFromGuest(invocationPtr, invocationLength, resultPtrPtr, resultLengthPtr);
    }

    private static int CopyValue(Func<int, int> malloc, Memory memory, ReadOnlySpan<byte> value)
    {
        var resultPtr = malloc(value.Length);
        if (resultPtr == 0)
        {
            throw new InvalidOperationException($"malloc failed when trying to allocate {value.Length} bytes");
        }

        var destinationSpan = memory.GetSpan(resultPtr, value.Length);
        value.CopyTo(destinationSpan);
        return resultPtr;
    }
}

public delegate byte[]? AssemblyLoadCallback(string assemblyName);
