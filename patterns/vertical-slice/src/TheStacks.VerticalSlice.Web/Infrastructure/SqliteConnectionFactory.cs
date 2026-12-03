using Microsoft.Data.Sqlite;

namespace TheStacks.VerticalSlice.Web.Infrastructure;

/// <summary>
/// The one shared connection factory. Feature slices open their own connections
/// from it and keep their SQL and mapping inside the feature folder.
/// </summary>
public sealed class SqliteConnectionFactory(DatabaseHost database)
{
    public string ConnectionString => database.ConnectionString;

    public async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken = default)
    {
        var connection = new SqliteConnection(database.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
