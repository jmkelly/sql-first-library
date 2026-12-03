using Microsoft.Extensions.Logging;

namespace TheStacks.Cqrs.Infrastructure.Bootstrap;

/// <summary>
/// Owns the SQLite database file for the lifetime of the process.
/// The file lives under the app's data directory unless Database:Path points
/// somewhere else (tests use a temporary file).
/// </summary>
public sealed class DatabaseHost(
    string databasePath,
    ILogger<DatabaseHost> logger)
{
    public string ConnectionString { get; private set; } = string.Empty;

    public string DatabaseName => DatabaseBootstrapper.LogicalDatabaseName;

    public string DatabasePath { get; } = databasePath;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ConnectionString = await DatabaseBootstrapper.InitializeAsync(
            DatabasePath,
            cancellationToken);

        logger.LogInformation("SQLite database {Database} is ready at {Path}.", DatabaseName, DatabasePath);
    }
}
