namespace TheStacks.Clean.Domain;

/// <summary>
/// A rule of the library has been broken. The message is part of the public
/// API contract, so the adapters can surface it verbatim as a 400 response.
/// </summary>
public sealed class RuleViolationException : Exception
{
    public RuleViolationException(string message)
        : base(message)
    {
    }
}
