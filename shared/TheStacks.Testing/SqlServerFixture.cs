using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;
using Xunit;

namespace TheStacks.Testing;

/// <summary>
/// One SQL Server for a test run. Set STACKS_TEST_CONNECTION_STRING to reuse
/// the compose server; otherwise a Testcontainers SQL Server 2022 starts on demand.
/// Tests create their own database and isolate rows with unique values.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private MsSqlContainer? _container;

    public string AdminConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable("STACKS_TEST_CONNECTION_STRING");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            AdminConnectionString = configured;
            return;
        }

        _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await _container.StartAsync();
        AdminConnectionString = _container.GetConnectionString();
    }

    public async Task<string> CreateDatabaseAsync(string databaseName, CancellationToken ct = default)
    {
        await using var connection = new SqlConnection(AdminConnectionString);
        await connection.OpenAsync(ct);

        await using var command = connection.CreateCommand();
        command.CommandText = $"IF DB_ID(N'{databaseName}') IS NULL CREATE DATABASE [{databaseName}];";
        command.CommandTimeout = 120;
        await command.ExecuteNonQueryAsync(ct);

        return new SqlConnectionStringBuilder(AdminConnectionString)
        {
            InitialCatalog = databaseName
        }.ConnectionString;
    }

    public async Task DropDatabaseAsync(string databaseName, CancellationToken ct = default)
    {
        await using var connection = new SqlConnection(AdminConnectionString);
        await connection.OpenAsync(ct);

        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            IF DB_ID(N'{databaseName}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{databaseName}];
            END;
            """;
        command.CommandTimeout = 120;
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }
}
