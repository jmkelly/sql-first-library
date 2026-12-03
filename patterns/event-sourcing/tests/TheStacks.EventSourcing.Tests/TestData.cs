using Microsoft.Data.Sqlite;
using TheStacks.EventSourcing.Domain.Events;
using TheStacks.EventSourcing.Infrastructure.Database;
using TheStacks.EventSourcing.Infrastructure.Events;
using TheStacks.EventSourcing.Infrastructure.Projections;

namespace TheStacks.EventSourcing.Tests;

/// <summary>
/// Creates test members and books the event-sourced way, so a projection
/// rebuild still contains them.
/// </summary>
public sealed class TestData
{
    private readonly DatabaseConnection _database;
    private readonly EventStore _eventStore;
    private readonly EventProjector _projector;

    public TestData(
        DatabaseConnection database,
        EventStore eventStore,
        EventProjector projector)
    {
        _database = database;
        _eventStore = eventStore;
        _projector = projector;
    }

    public async Task<int> CreateMemberAsync(bool isActive = true)
    {
        var suffix = Guid.NewGuid().ToString("N");

        await using var connection = _database.Create();
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction(deferred: false);

        var memberId = await AggregateIdAllocator.NextAsync(connection, transaction, "member");
        var registered = new MemberRegistered(
            memberId,
            $"Test Member {suffix}",
            $"{suffix}@test.local",
            isActive,
            DateTime.UtcNow);

        await AppendAndProjectAsync(connection, transaction, StreamIds.Member(memberId), 0, registered);
        await transaction.CommitAsync();

        return memberId;
    }

    public async Task<int> CreateBookAsync()
    {
        var suffix = Guid.NewGuid().ToString("N");

        await using var connection = _database.Create();
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction(deferred: false);

        var bookId = await AggregateIdAllocator.NextAsync(connection, transaction, "book");
        var added = new BookAdded(
            bookId,
            $"Test Book {suffix}",
            "Test Author",
            $"TEST-{suffix}");

        await AppendAndProjectAsync(connection, transaction, StreamIds.Book(bookId), 0, added);
        await transaction.CommitAsync();

        return bookId;
    }

    public async Task AppendAndProjectAsync(
        string streamId,
        int expectedVersion,
        LibraryEvent libraryEvent,
        DateTime? occurredAt = null)
    {
        await using var connection = _database.Create();
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction(deferred: false);

        await AppendAndProjectAsync(
            connection,
            transaction,
            streamId,
            expectedVersion,
            libraryEvent,
            occurredAt);

        await transaction.CommitAsync();
    }

    private async Task AppendAndProjectAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string streamId,
        int expectedVersion,
        LibraryEvent libraryEvent,
        DateTime? occurredAt = null)
    {
        await _eventStore.AppendAsync(
            connection,
            transaction,
            streamId,
            expectedVersion,
            libraryEvent,
            occurredAt ?? DateTime.UtcNow);

        await _projector.ApplyAsync(connection, transaction, streamId, libraryEvent);
    }
}
