using Microsoft.Data.Sqlite;

namespace TheStacks.ModularMonolith.Web;

/// <summary>
/// Resolves the SQLite database used by the demo. A configured
/// ConnectionStrings:StacksModularMonolith wins; otherwise
/// STACKS_CONNECTION_STRING is used when it names a SQLite file; otherwise the
/// app creates StacksModularMonolith.db under its own data directory. The file
/// is never dropped.
/// </summary>
public sealed class DatabaseHost
{
    public const string DefaultFileName = "StacksModularMonolith.db";

    private readonly IConfiguration _configuration;
    private readonly ILogger<DatabaseHost> _logger;

    public DatabaseHost(IConfiguration configuration, ILogger<DatabaseHost> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public string ConnectionString { get; private set; } = string.Empty;

    public string DatabaseName { get; private set; } = DefaultFileName;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        var configured = _configuration.GetConnectionString("StacksModularMonolith");

        if (string.IsNullOrWhiteSpace(configured))
        {
            var fromEnvironment = Environment.GetEnvironmentVariable("STACKS_CONNECTION_STRING");
            if (!string.IsNullOrWhiteSpace(fromEnvironment))
            {
                if (LooksLikeSqlite(fromEnvironment))
                {
                    configured = fromEnvironment;
                }
                else
                {
                    _logger.LogWarning(
                        "Ignoring STACKS_CONNECTION_STRING because it is not a SQLite connection string.");
                }
            }
        }

        var builder = string.IsNullOrWhiteSpace(configured)
            ? DefaultBuilder()
            : Parse(configured);

        if (string.IsNullOrWhiteSpace(builder.DataSource))
        {
            builder = DefaultBuilder();
        }

        if (IsFilePath(builder.DataSource))
        {
            var fullPath = Path.GetFullPath(builder.DataSource);
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            builder.DataSource = fullPath;
            DatabaseName = Path.GetFileName(fullPath);
        }
        else
        {
            DatabaseName = builder.DataSource;
        }

        ConnectionString = builder.ToString();

        _logger.LogInformation(
            "Using SQLite database {Database} at {DataSource}.",
            DatabaseName,
            builder.DataSource);

        return Task.CompletedTask;
    }

    private static SqliteConnectionStringBuilder DefaultBuilder()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "data");
        Directory.CreateDirectory(directory);

        return new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, DefaultFileName)
        };
    }

    private static SqliteConnectionStringBuilder Parse(string value)
    {
        // Accept a full connection string, a file: URI, or a bare path.
        if (value.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ||
            !value.Contains('='))
        {
            return new SqliteConnectionStringBuilder { DataSource = value };
        }

        return new SqliteConnectionStringBuilder(value);
    }

    private static bool LooksLikeSqlite(string value) =>
        !value.Contains('=') ||
        value.Contains("Data Source", StringComparison.OrdinalIgnoreCase) ||
        value.Contains("DataSource", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("file:", StringComparison.OrdinalIgnoreCase);

    private static bool IsFilePath(string dataSource) =>
        !string.IsNullOrWhiteSpace(dataSource) &&
        !dataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase) &&
        !dataSource.StartsWith("file:", StringComparison.OrdinalIgnoreCase);
}
