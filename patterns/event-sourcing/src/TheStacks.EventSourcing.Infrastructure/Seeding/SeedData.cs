using TheStacks.EventSourcing.Domain.Events;
using TheStacks.EventSourcing.Infrastructure.Events;

namespace TheStacks.EventSourcing.Infrastructure.Seeding;

public sealed record SeedEvent(string StreamId, LibraryEvent Event, DateTime OccurredAt);

/// <summary>
/// Catalogue and membership are seeded as events, not as projection rows.
/// A projection rebuild therefore restores the whole library from the log.
/// Values are the contract's eight books and three members.
/// </summary>
public static class SeedData
{
    public static IReadOnlyList<SeedEvent> Create(DateTime occurredAt) =>
    [
        new(StreamIds.Book(1), new BookAdded(1, "The Pragmatic Programmer", "Andrew Hunt & David Thomas", "978-0201616224"), occurredAt),
        new(StreamIds.Book(2), new BookAdded(2, "Designing Data-Intensive Applications", "Martin Kleppmann", "978-1449373320"), occurredAt),
        new(StreamIds.Book(3), new BookAdded(3, "Clean Code", "Robert C. Martin", "978-0132350884"), occurredAt),
        new(StreamIds.Book(4), new BookAdded(4, "The Mythical Man-Month", "Frederick P. Brooks Jr.", "978-0201835953"), occurredAt),
        new(StreamIds.Book(5), new BookAdded(5, "Refactoring", "Martin Fowler", "978-0134757599"), occurredAt),
        new(StreamIds.Book(6), new BookAdded(6, "Working Effectively with Legacy Code", "Michael C. Feathers", "978-0131177055"), occurredAt),
        new(StreamIds.Book(7), new BookAdded(7, "Domain-Driven Design", "Eric Evans", "978-0321125217"), occurredAt),
        new(StreamIds.Book(8), new BookAdded(8, "SQL Server Query Tuning and Optimization", "Benjamin Nevarez", "978-1803242620"), occurredAt),
        new(StreamIds.Member(1), new MemberRegistered(1, "Ada Lovelace", "ada@example.com", true, occurredAt), occurredAt),
        new(StreamIds.Member(2), new MemberRegistered(2, "Grace Hopper", "grace@example.com", true, occurredAt), occurredAt),
        new(StreamIds.Member(3), new MemberRegistered(3, "Alan Turing", "alan@example.com", false, occurredAt), occurredAt)
    ];
}
