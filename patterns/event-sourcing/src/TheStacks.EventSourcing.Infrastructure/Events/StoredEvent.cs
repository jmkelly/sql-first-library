using TheStacks.EventSourcing.Domain.Events;

namespace TheStacks.EventSourcing.Infrastructure.Events;

public sealed record StoredEvent(
    long GlobalPosition,
    string StreamId,
    int StreamVersion,
    string EventType,
    string Payload,
    DateTime OccurredAt)
{
    public LibraryEvent Deserialize() => EventSerializer.Deserialize(EventType, Payload);
}
