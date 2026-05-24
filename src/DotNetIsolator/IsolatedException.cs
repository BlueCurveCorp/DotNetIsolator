namespace DotNetIsolator;

public sealed class IsolatedException : Exception
{
    public IsolatedException()
    {
    }

    public IsolatedException(string? message) : base(message)
    {
    }

    public IsolatedException(string? message, Exception? inner) : base(message, inner)
    {
    }
}