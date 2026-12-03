namespace TheStacks.Ddd.Domain.Common;

/// <summary>
/// Base class for aggregate roots. Aggregates record domain events while they
/// change; the persistence boundary dispatches them after the transaction commits.
/// </summary>
public abstract class AggregateRoot
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;

    protected void Record(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}
