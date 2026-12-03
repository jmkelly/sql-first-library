namespace TheStacks.Ddd.Domain.Common;

/// <summary>A fact that happened in the domain, raised by an aggregate.</summary>
public interface IDomainEvent
{
    DateTime OccurredAt { get; }
}
