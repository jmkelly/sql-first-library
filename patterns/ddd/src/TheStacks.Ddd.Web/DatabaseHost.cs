using Microsoft.Data.Sqlite;

namespace TheStacks.Ddd.Web;

/// <summary>
/// Owns the SQLite database file. Configuration can point at another file
/// (tests use a temporary one); otherwise the app keeps StacksDdd.db in
/// App_Data under its content root. There is no database server to start.
/// </summary>
public sealed class DatabaseHost(
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<DatabaseHost> logger)
{
    public const string DatabaseName = "StacksDdd";
    public const string FileName = "StacksDdd.db";

    public string DatabasePath { get; private set; } = string.Empty;

    public string ConnectionString { get; private set; } = string.Empty;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        var configured = configuration.GetConnectionString(DatabaseName);

        var builder = string.IsNullOrWhiteSpace(configured)
            ? new SqliteConnectionStringBuilder
            {
                DataSource = Path.Combine(environment.ContentRootPath, "App_Data", FileName)
            }
            : configured.Contains('=', StringComparison.Ordinal)
                ? new SqliteConnectionStringBuilder(configured)
                : new SqliteConnectionStringBuilder { DataSource = configured };

        if (string.IsNullOrWhiteSpace(builder.DataSource))
        {
            throw new InvalidOperationException("A SQLite database path is required.");
        }

        var dataSource = Path.IsPathRooted(builder.DataSource)
            ? builder.DataSource
            : Path.Combine(environment.ContentRootPath, builder.DataSource);

        DatabasePath = Path.GetFullPath(dataSource);

        var directory = Path.GetDirectoryName(DatabasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        builder.DataSource = DatabasePath;
        builder.Mode = SqliteOpenMode.ReadWriteCreate;
        builder.ForeignKeys = true;
        builder.DefaultTimeout = 30;

        ConnectionString = builder.ConnectionString;

        logger.LogInformation("Using SQLite database {DatabasePath}.", DatabasePath);

        return Task.CompletedTask;
    }
}
