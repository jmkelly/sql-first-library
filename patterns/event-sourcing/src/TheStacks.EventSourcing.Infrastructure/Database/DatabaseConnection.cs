using Microsoft.Data.Sqlite;

namespace TheStacks.EventSourcing.Infrastructure.Database;

/// <summary>
/// A small mutable connection-string holder. <see cref="DatabaseHost"/> fills it
/// once the SQLite file is ready; tests fill it with their temporary file.
/// </summary>
public sealed class DatabaseConnection
{
    public string ConnectionString { get; set; } = string.Empty;

    public SqliteConnection Create()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            throw new InvalidOperationException("The SQLite connection string has not been configured.");
        }

        return new SqliteConnection(ConnectionString);
    }
}
