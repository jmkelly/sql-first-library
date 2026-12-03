using Microsoft.Data.Sqlite;
using TheStacks.EventSourcing.Domain;
using TheStacks.EventSourcing.Infrastructure.Database;
using TheStacks.EventSourcing.Infrastructure.Events;
using TheStacks.EventSourcing.Infrastructure.Projections;

namespace TheStacks.EventSourcing.Infrastructure.Seeding;

/// <summary>
/// Appends the reference-data streams exactly once. If the stream already has
/// events it is left alone, so a restart never duplicates the catalogue.
/// </summary>
public sealed class SeedService
{
    private readonly DatabaseConnection _database;
    private readonly EventStore _eventStore;
    private readonly EventProjector _projector;

    public SeedService(
        DatabaseConnection database,
        EventStore eventStore,
        EventProjector projector)
    {
        _database = database;
        _eventStore = eventStore;
        _projector = projector;
    }

    public async Task EnsureSeededAsync(CancellationToken cancellationToken = default)
    {
        var occurredAt = DateTime.UtcNow;

        foreach (var seed in SeedData.Create(occurredAt))
        {
            await using var connection = _database.Create();
            await connection.OpenAsync(cancellationToken);
            await using var transaction = connection.BeginTransaction(deferred: false);

            await using (var check = connection.CreateCommand())
            {
                check.Transaction = transaction;
                check.CommandText = "SELECT COUNT(*) FROM Events WHERE StreamId = $StreamId;";
                check.Parameters.AddWithValue("$StreamId", seed.StreamId);

                var count = Convert.ToInt32(await check.ExecuteScalarAsync(cancellationToken));
                if (count > 0)
                {
                    await transaction.CommitAsync(cancellationToken);
                    continue;
                }
            }

            try
            {
                await _eventStore.AppendAsync(
                    connection,
                    transaction,
                    seed.StreamId,
                    expectedVersion: 0,
                    seed.Event,
                    seed.OccurredAt,
                    cancellationToken);

                await _projector.ApplyAsync(
                    connection,
                    transaction,
                    seed.StreamId,
                    seed.Event,
                    cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
            catch (ConcurrencyException)
            {
                // Another instance seeded the same stream first. Its event is the
                // canonical one; leave ours rolled back.
                await transaction.RollbackAsync(cancellationToken);
            }
        }
    }
}
