using Microsoft.Data.Sqlite;

namespace TheStacks.VerticalSlice.Web.Infrastructure;

/// <summary>
/// Owns the SQLite file for the lifetime of the process. By default the file is
/// data/StacksVerticalSlice.db under the app binary. A configured SQLite connection
/// string (ConnectionStrings:StacksVerticalSlice or STACKS_CONNECTION_STRING) wins,
/// and STACKS_DB_DIR can move the default file.
/// </summary>
public sealed class DatabaseHost(
    IConfiguration configuration,
    ILogger<DatabaseHost> logger)
{
    public string DatabasePath { get; private set; } = string.Empty;

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        var configured = configuration.GetConnectionString(DatabaseBootstrapper.DatabaseName)
            ?? Environment.GetEnvironmentVariable("STACKS_CONNECTION_STRING");

        if (!string.IsNullOrWhiteSpace(configured))
        {
            ConnectionString = configured;

            var builder = new SqliteConnectionStringBuilder(configured);
            if (!string.IsNullOrWhiteSpace(builder.DataSource))
            {
                DatabasePath = Path.GetFullPath(builder.DataSource);
                var configuredDirectory = Path.GetDirectoryName(DatabasePath);
                if (!string.IsNullOrWhiteSpace(configuredDirectory))
                {
                    Directory.CreateDirectory(configuredDirectory);
                }
            }
        }
        else
        {
            var dataDirectory = Environment.GetEnvironmentVariable("STACKS_DB_DIR")
                ?? Path.Combine(AppContext.BaseDirectory, "data");

            Directory.CreateDirectory(dataDirectory);
            DatabasePath = Path.Combine(dataDirectory, DatabaseBootstrapper.DatabaseFileName);

            ConnectionString = new SqliteConnectionStringBuilder
            {
                DataSource = DatabasePath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                ForeignKeys = true,
                DefaultTimeout = 30,
                Pooling = true
            }.ConnectionString;
        }

        await DatabaseBootstrapper.InitializeAsync(ConnectionString, cancellationToken);

        logger.LogInformation(
            "SQLite database {DatabasePath} is ready.",
            DatabasePath);
    }
}
