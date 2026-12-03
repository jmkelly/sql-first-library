using Microsoft.Data.Sqlite;

namespace TheStacks.Dapper.Web.Data;

/// <summary>
/// Resolves the SQLite database file. Resolution order:
/// ConnectionStrings:StacksDapper, STACKS_CONNECTION_STRING, then
/// &lt;content root&gt;/data/StacksDapper.db. No server or container is involved.
/// </summary>
public sealed class DatabaseHost
{
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<DatabaseHost> _logger;

    public DatabaseHost(
        IConfiguration configuration,
        IHostEnvironment environment,
        ILogger<DatabaseHost> logger)
    {
        _configuration = configuration;
        _environment = environment;
        _logger = logger;
    }

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task StartAsync(CancellationToken ct = default)
    {
        var configured = _configuration.GetConnectionString(DatabaseBootstrapper.DatabaseName)
            ?? Environment.GetEnvironmentVariable("STACKS_CONNECTION_STRING");

        if (!string.IsNullOrWhiteSpace(configured))
        {
            ConnectionString = configured;
            EnsureParentDirectory(configured);
            _logger.LogInformation("Using configured SQLite connection.");
        }
        else
        {
            var dataDirectory = Path.Combine(_environment.ContentRootPath, "data");
            Directory.CreateDirectory(dataDirectory);

            var databasePath = Path.Combine(dataDirectory, DatabaseBootstrapper.DatabaseFileName);
            ConnectionString = new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = SqliteOpenMode.ReadWriteCreate
            }.ToString();

            _logger.LogInformation("Using SQLite database {DatabasePath}.", databasePath);
        }

        await DatabaseBootstrapper.InitializeAsync(ConnectionString, ct);
        _logger.LogInformation("Database {Database} is ready.", DatabaseBootstrapper.DatabaseName);
    }

    private static void EnsureParentDirectory(string connectionString)
    {
        var dataSource = new SqliteConnectionStringBuilder(connectionString).DataSource;

        if (string.IsNullOrWhiteSpace(dataSource)
            || dataSource == ":memory:"
            || dataSource.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(dataSource));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
}
