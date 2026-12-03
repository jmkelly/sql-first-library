namespace TheStacks.Layered.Application.Exceptions;

/// <summary>
/// A lending rule was broken. The web layer maps this to HTTP 400.
/// </summary>
public sealed class BusinessRuleException : Exception
{
    public BusinessRuleException(string message)
        : base(message)
    {
    }
}
