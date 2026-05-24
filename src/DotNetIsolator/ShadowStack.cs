using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using Wasmtime;

namespace DotNetIsolator;

internal class ShadowStack : IDisposable
{
    private const int Length = 8 * 1024; // It's only used for passing small numbers of parameters, so this is huge

    private readonly Memory memory;
    private readonly Action<int> free;
    private readonly int stackBasePtr;
    private int _stackPtr;

    public ShadowStack(Memory memory, Func<int, int> malloc, Action<int> free)
    {
        this.memory = memory;
        this.free = free;

        this.stackBasePtr = malloc(Length);
        if (this.stackBasePtr == 0)
        {
            throw new InvalidOperationException("Failed to malloc ShadowStack");
        }

        this._stackPtr = this.stackBasePtr;
    }

    public ShadowStackEntry<T> Push<T>() where T : unmanaged
    {
        var ptr = this._stackPtr;

        var len = Unsafe.SizeOf<T>();
        this._stackPtr += len;

        var valueBytes = this.memory.GetSpan(ptr, len);
        ref var value = ref MemoryMarshal.AsRef<T>(valueBytes);

        return new ShadowStackEntry<T>(this, ref value, ptr);
    }

    public void Pop<T>(int expectedAddress) where T : unmanaged
    {
        var len = Unsafe.SizeOf<T>();
        this._stackPtr -= len;

        if (this._stackPtr != expectedAddress)
        {
            throw new InvalidOperationException("Mismatching push/pop");
        }

        var resultBytes = this.memory.GetSpan(this._stackPtr, len);
        resultBytes.Clear();
    }

    public void Dispose()
    {
        this.free(this.stackBasePtr);
    }
}
