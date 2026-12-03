using Microsoft.Data.Sqlite;

namespace TheStacks.EventSourcing.Infrastructure.Database;

/// <summary>
/// Allocates aggregate ids from an INTEGER PRIMARY KEY AUTOINCREMENT table and
/// reads last_insert_rowid(). Loan ids start at 1; member and book allocations
/// start above the seed ids so tests never collide with the catalogue.
/// </summary>
public sealed class AggregateIdAllocator
{
    private readonly DatabaseConnection _database;

    public AggregateIdAllocator(DatabaseConnection database)
    {
        _database = database;
    }

    public async Task<int> NextAsync(string kind, CancellationToken cancellationToken = default)
    {
        await using var connection = _database.Create();
        await connection.OpenAsync(cancellationToken);
        return await NextAsync(connection, transaction: null, kind, cancellationToken);
    }

    public static async Task<int> NextAsync(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string kind,
        CancellationToken cancellationToken = default)
    {
        var table = kind switch
        {
            "loan" => "LoanIds",
            "member" => "MemberIds",
            "book" => "BookIds",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown id kind.")
        };

        await using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = $"INSERT INTO {table} DEFAULT VALUES;";
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var read = connection.CreateCommand();
        read.Transaction = transaction;
        read.CommandText = "SELECT last_insert_rowid();";
        return Convert.ToInt32(await read.ExecuteScalarAsync(cancellationToken));
    }
}
