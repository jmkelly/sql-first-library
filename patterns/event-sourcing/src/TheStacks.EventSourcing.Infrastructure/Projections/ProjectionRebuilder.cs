using Microsoft.Data.Sqlite;
using TheStacks.EventSourcing.Infrastructure.Database;
using TheStacks.EventSourcing.Infrastructure.Events;

namespace TheStacks.EventSourcing.Infrastructure.Projections;

/// <summary>
/// Rebuilds every read table from the Events table. This is the disposable
/// projection path: tests call it after truncating the read tables, and startup
/// uses it to guarantee the read model matches the log.
/// </summary>
public sealed class ProjectionRebuilder
{
    private readonly DatabaseConnection _database;
    private readonly EventStore _eventStore;
    private readonly EventProjector _projector;

    public ProjectionRebuilder(
        DatabaseConnection database,
        EventStore eventStore,
        EventProjector projector)
    {
        _database = database;
        _eventStore = eventStore;
        _projector = projector;
    }

    public async Task RebuildAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = _database.Create();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = connection.BeginTransaction(deferred: false);

        await using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = """
                DELETE FROM Loans;
                DELETE FROM Books;
                DELETE FROM Members;
                """;
            await clear.ExecuteNonQueryAsync(cancellationToken);
        }

        var events = await _eventStore.ReadAllAsync(connection, transaction, cancellationToken);

        foreach (var storedEvent in events)
        {
            await _projector.ApplyAsync(
                connection,
                transaction,
                storedEvent.StreamId,
                storedEvent.Deserialize(),
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }
}
