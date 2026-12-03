using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace TheStacks.SqlFirst.Web.Data;

/// <summary>
/// Owns the SQL Server instance for the lifetime of the process.
/// By default it starts the SQL Server 2022 test container on demand.
/// Set ConnectionStrings:StacksSqlFirst (or STACKS_CONNECTION_STRING) to use
/// an existing server instead.
/// </summary>
public sealed class DatabaseHost : IAsyncDisposable
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<DatabaseHost> _logger;
    private MsSqlContainer? _container;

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
            _logger.LogInformation("Using configured SQL Server connection.");
        }
        else
        {
            _logger.LogInformation("Starting SQL Server 2022 test container (first run can take a minute)...");

            _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
                .Build();

            await _container.StartAsync(cancellationToken);
            ConnectionString = _container.GetConnectionString();
            _logger.LogInformation("SQL Server test container started.");
        }

        await DatabaseBootstrapper.InitializeAsync(ConnectionString, cancellationToken);

        ConnectionString = new SqlConnectionStringBuilder(ConnectionString)
        {
            InitialCatalog = DatabaseBootstrapper.DatabaseName
        }.ConnectionString;

        _logger.LogInformation("Database {Database} is ready.", DatabaseBootstrapper.DatabaseName);
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }
}
