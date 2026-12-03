namespace TheStacks.Layered.Application.Exceptions;

/// <summary>
/// A requested member, book or loan does not exist. The web layer maps this
/// to HTTP 404.
/// </summary>
public sealed class NotFoundException : Exception
{
    public NotFoundException(string message)
        : base(message)
    {
    }
}
