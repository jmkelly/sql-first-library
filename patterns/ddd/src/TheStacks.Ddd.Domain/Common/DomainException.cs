namespace TheStacks.Ddd.Domain.Common;

public enum DomainErrorKind
{
    RuleViolation,
    NotFound
}

/// <summary>
/// Base for failures that belong to the domain. The web edge translates
/// rule violations to 400 and not-found failures to 404.
/// </summary>
public abstract class DomainException(string message) : Exception(message)
{
    public abstract DomainErrorKind Kind { get; }
}
