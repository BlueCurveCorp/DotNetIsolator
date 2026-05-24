namespace DotNetIsolator;

internal readonly ref struct ShadowStackEntry<T> where T : unmanaged
{
    public readonly ref T Value;
    public readonly int Address;
    private readonly ShadowStack owner;

    public ShadowStackEntry(ShadowStack owner, ref T value, int address)
    {
        this.owner = owner;
        this.Value = ref value;
        this.Address = address;
    }

    public void Pop()
    {
        this.owner.Pop<T>(this.Address);
    }
}
