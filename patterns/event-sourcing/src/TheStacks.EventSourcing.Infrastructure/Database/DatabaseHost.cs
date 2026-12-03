using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace TheStacks.EventSourcing.Infrastructure.Database;

/// <summary>
/// Owns the SQLite database file for the lifetime of the process. By default the
/// file lives at AppContext.BaseDirectory/data/StacksEventSourcing.db.
/// ConnectionStrings:StacksEventSourcing can point at another file (or supply a
/// complete SQLite connection string).
/// </summary>
public sealed class DatabaseHost
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<DatabaseHost> _logger;
    private readonly DatabaseConnection _database;

    public DatabaseHost(
        IConfiguration configuration,
        ILogger<DatabaseHost> logger,
        DatabaseConnection database)
    {
        _configuration = configuration;
        _logger = logger;
        _database = database;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        var configured = _configuration.GetConnectionString(DatabaseBootstrapper.DatabaseName)
            ?? Environment.GetEnvironmentVariable("STACKS_CONNECTION_STRING");

        string connectionString;
        if (string.IsNullOrWhiteSpace(configured))
        {
            connectionString = DatabaseBootstrapper.BuildConnectionString(
                DatabaseBootstrapper.DefaultDatabasePath);
            _logger.LogInformation("Using default SQLite database file.");
        }
        else if (configured.Contains('=', StringComparison.Ordinal))
        {
            connectionString = configured;
            _logger.LogInformation("Using configured SQLite connection.");
        }
        else
        {
            connectionString = DatabaseBootstrapper.BuildConnectionString(configured);
            _logger.LogInformation("Using configured SQLite database file.");
        }

        _database.ConnectionString = await DatabaseBootstrapper.InitializeAsync(
            connectionString,
            cancellationToken);

        _logger.LogInformation(
            "SQLite database {Database} is ready.",
            DatabaseBootstrapper.DatabaseFileName);
    }
}
