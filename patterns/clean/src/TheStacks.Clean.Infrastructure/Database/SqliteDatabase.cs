using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace TheStacks.Clean.Infrastructure.Database;

/// <summary>
/// Resolves the SQLite file the app owns. A configured connection string wins,
/// then STACKS_CONNECTION_STRING, then StacksClean.db in the app's data folder.
/// No database server and no container are involved.
/// </summary>
public sealed class SqliteDatabase
{
    public const string DatabaseName = "StacksClean";
    public const string FileName = "StacksClean.db";

    public SqliteDatabase(IConfiguration configuration, ILogger<SqliteDatabase> logger)
    {
        var configured = configuration.GetConnectionString(DatabaseName)
            ?? Environment.GetEnvironmentVariable("STACKS_CONNECTION_STRING");

        SqliteConnectionStringBuilder builder;
        if (!string.IsNullOrWhiteSpace(configured))
        {
            builder = configured.Contains('=', StringComparison.Ordinal)
                ? new SqliteConnectionStringBuilder(configured)
                : new SqliteConnectionStringBuilder { DataSource = configured };

            if (string.IsNullOrWhiteSpace(builder.DataSource))
            {
                throw new InvalidOperationException(
                    "The configured SQLite connection string has no Data Source.");
            }
        }
        else
        {
            var dataDirectory = Path.Combine(AppContext.BaseDirectory, "data");
            Directory.CreateDirectory(dataDirectory);

            builder = new SqliteConnectionStringBuilder
            {
                DataSource = Path.Combine(dataDirectory, FileName),
                DefaultTimeout = 30,
                ForeignKeys = true,
                Pooling = true
            };
        }

        // A configured string keeps its own options; fill in the two that matter
        // for the demo if the caller left them at their defaults.
        if (builder.DefaultTimeout <= 0)
        {
            builder.DefaultTimeout = 30;
        }

        builder.ForeignKeys = true;

        ConnectionString = builder.ToString();
        DatabasePath = new SqliteConnectionStringBuilder(ConnectionString).DataSource;

        EnsureParentDirectory(DatabasePath);

        logger.LogInformation("Using SQLite database {DatabasePath}.", DatabasePath);
    }

    public string ConnectionString { get; }

    public string DatabasePath { get; }

    private static void EnsureParentDirectory(string dataSource)
    {
        if (string.IsNullOrWhiteSpace(dataSource) ||
            dataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var fullPath = Path.GetFullPath(dataSource);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
}
