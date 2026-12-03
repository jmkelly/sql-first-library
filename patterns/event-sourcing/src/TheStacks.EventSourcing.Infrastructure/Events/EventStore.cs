using Microsoft.Data.Sqlite;
using TheStacks.EventSourcing.Domain;
using TheStacks.EventSourcing.Domain.Events;
using TheStacks.EventSourcing.Infrastructure.Database;

namespace TheStacks.EventSourcing.Infrastructure.Events;

/// <summary>
/// Append-only persistence for event streams. Callers open a BEGIN IMMEDIATE
/// transaction, so one writer at a time sees the current stream version. The
/// unique (StreamId, StreamVersion) index is the final backstop, and the caller
/// applies projections in the same transaction.
/// </summary>
public sealed class EventStore
{
    private readonly DatabaseConnection _database;

    public EventStore(DatabaseConnection database)
    {
        _database = database;
    }

    public async Task<IReadOnlyList<StoredEvent>> ReadStreamAsync(
        string streamId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = _database.Create();
        await connection.OpenAsync(cancellationToken);
        return await ReadStreamAsync(connection, transaction: null, streamId, cancellationToken);
    }

    public async Task<IReadOnlyList<StoredEvent>> ReadStreamAsync(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string streamId,
        CancellationToken cancellationToken = default)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT GlobalPosition, StreamId, StreamVersion, EventType, Payload, OccurredAt
            FROM Events
            WHERE StreamId = $StreamId
            ORDER BY StreamVersion;
            """;
        command.Parameters.AddWithValue("$StreamId", streamId);

        var events = new List<StoredEvent>();

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            events.Add(Read(reader));
        }

        return events;
    }

    public async Task<IReadOnlyList<StoredEvent>> ReadAllAsync(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        CancellationToken cancellationToken = default)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT GlobalPosition, StreamId, StreamVersion, EventType, Payload, OccurredAt
            FROM Events
            ORDER BY GlobalPosition;
            """;

        var events = new List<StoredEvent>();

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            events.Add(Read(reader));
        }

        return events;
    }

    public async Task AppendAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string streamId,
        int expectedVersion,
        LibraryEvent libraryEvent,
        DateTime occurredAt,
        CancellationToken cancellationToken = default)
    {
        await using (var check = connection.CreateCommand())
        {
            check.Transaction = transaction;
            check.CommandText = """
                SELECT COALESCE(MAX(StreamVersion), 0)
                FROM Events
                WHERE StreamId = $StreamId;
                """;
            check.Parameters.AddWithValue("$StreamId", streamId);

            var currentVersion = Convert.ToInt32(await check.ExecuteScalarAsync(cancellationToken));
            if (currentVersion != expectedVersion)
            {
                throw new ConcurrencyException();
            }
        }

        var eventType = EventSerializer.TypeOf(libraryEvent);
        var payload = EventSerializer.Serialize(libraryEvent);

        await using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO Events (StreamId, StreamVersion, EventType, Payload, OccurredAt)
            VALUES ($StreamId, $StreamVersion, $EventType, $Payload, $OccurredAt);
            """;
        insert.Parameters.AddWithValue("$StreamId", streamId);
        insert.Parameters.AddWithValue("$StreamVersion", expectedVersion + 1);
        insert.Parameters.AddWithValue("$EventType", eventType);
        insert.Parameters.AddWithValue("$Payload", payload);
        insert.Parameters.AddWithValue("$OccurredAt", SqliteTime.Format(occurredAt));

        try
        {
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqliteException exception)
            when (SqliteErrors.IsUniqueViolation(exception, "Events.StreamId"))
        {
            throw new ConcurrencyException();
        }
    }

    private static StoredEvent Read(SqliteDataReader reader) =>
        new(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.GetInt32(2),
            reader.GetString(3),
            reader.GetString(4),
            SqliteTime.Parse(reader.GetString(5)));
}
