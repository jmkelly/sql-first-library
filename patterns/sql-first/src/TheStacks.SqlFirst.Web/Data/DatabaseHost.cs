using Microsoft.Data.Sqlite;

namespace TheStacks.SqlFirst.Web.Data;

/// <summary>
/// Owns the SQLite file for the lifetime of the process. The demo has no
/// database server and no Docker dependency.
/// </summary>
public sealed class DatabaseHost
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<DatabaseHost> _logger;

    public DatabaseHost(IConfiguration configuration, ILogger<DatabaseHost> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        var configured = _configuration.GetConnectionString("StacksSqlFirst")
            ?? Environment.GetEnvironmentVariable("STACKS_CONNECTION_STRING");

        if (!string.IsNullOrWhiteSpace(configured))
        {
            ConnectionString = configured;
            var builder = new SqliteConnectionStringBuilder(configured);
            if (!string.IsNullOrWhiteSpace(builder.DataSource))
            {
                var directory = Path.GetDirectoryName(Path.GetFullPath(builder.DataSource));
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }
            }
        }
        else
        {
            var dataDirectory = Environment.GetEnvironmentVariable("STACKS_DB_DIR")
                ?? Path.Combine(AppContext.BaseDirectory, "data");
            Directory.CreateDirectory(dataDirectory);
            ConnectionString = $"Data Source={Path.Combine(dataDirectory, $"{DatabaseBootstrapper.DatabaseName}.db")}";
        }

        await DatabaseBootstrapper.InitializeAsync(ConnectionString, cancellationToken);
        _logger.LogInformation("Database {Database} is ready.", DatabaseBootstrapper.DatabaseName);
    }
}
