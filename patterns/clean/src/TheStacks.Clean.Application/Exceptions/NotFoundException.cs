namespace TheStacks.Clean.Application.Exceptions;

/// <summary>
/// A requested entity does not exist. Web adapters translate this to 404.
/// </summary>
public sealed class NotFoundException : Exception
{
    public NotFoundException(string message)
        : base(message)
    {
    }
}
