using System.Reflection;
using Microsoft.Data.Sqlite;

namespace TheStacks.SqlFirst.Web.Data;

/// <summary>
/// Creates the SQLite schema, triggers, views and seed data from Data/Schema.sql.
/// SQLite has no stored procedures, so the borrow/return/pay rules live in
/// triggers and the database owns the JSON projections the API returns.
/// </summary>
public static class DatabaseBootstrapper
{
    public const string DatabaseName = "StacksSqlFirst";

    public static async Task InitializeAsync(string connectionString, CancellationToken cancellationToken = default)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (!string.IsNullOrWhiteSpace(builder.DataSource))
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(builder.DataSource));
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = SchemaSql.Value;
        command.CommandTimeout = 120;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static readonly Lazy<string> SchemaSql = new(() =>
    {
        var assembly = Assembly.GetExecutingAssembly();
        const string resourceName = "TheStacks.SqlFirst.Web.Data.Schema.sql";

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' was not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });
}
