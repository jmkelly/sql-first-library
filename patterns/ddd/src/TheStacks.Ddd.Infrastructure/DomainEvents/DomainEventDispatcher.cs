using Microsoft.Extensions.Logging;
using TheStacks.Ddd.Domain.Common;

namespace TheStacks.Ddd.Infrastructure.DomainEvents;

/// <summary>
/// In-process dispatcher. It runs every registered handler for every event the
/// transaction's aggregates recorded; there is no broker and no outbox.
/// </summary>
public sealed class DomainEventDispatcher(
    IEnumerable<IDomainEventHandler> handlers,
    ILogger<DomainEventDispatcher> logger) : IDomainEventDispatcher
{
    public async Task DispatchAsync(
        IReadOnlyCollection<IDomainEvent> domainEvents,
        CancellationToken cancellationToken = default)
    {
        foreach (var domainEvent in domainEvents)
        {
            logger.LogInformation("Dispatching domain event {EventType}.", domainEvent.GetType().Name);

            foreach (var handler in handlers)
            {
                await handler.HandleAsync(domainEvent, cancellationToken);
            }
        }
    }
}
