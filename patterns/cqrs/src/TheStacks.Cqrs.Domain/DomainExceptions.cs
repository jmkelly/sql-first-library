namespace TheStacks.Cqrs.Domain;

/// <summary>
/// The write-side error family. The web adapter turns a <see cref="DomainRuleException"/>
/// into a 400 and an <see cref="EntityNotFoundException"/> into a 404.
/// </summary>
public abstract class DomainException : Exception
{
    protected DomainException(string message) : base(message)
    {
    }
}

/// <summary>A request broke a lending rule.</summary>
public sealed class DomainRuleException : DomainException
{
    public DomainRuleException(string message) : base(message)
    {
    }
}

/// <summary>A member, book or loan referenced by a command does not exist.</summary>
public sealed class EntityNotFoundException : DomainException
{
    public EntityNotFoundException(string message) : base(message)
    {
    }
}
