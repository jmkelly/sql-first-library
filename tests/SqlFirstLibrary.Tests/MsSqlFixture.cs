using Microsoft.Data.SqlClient;
using SqlFirstLibrary.Web.Data;
using Testcontainers.MsSql;

namespace SqlFirstLibrary.Tests;

/// <summary>
/// One SQL Server container for the whole test run. Tests share the database,
/// so they run sequentially and isolate their data with unique members/books.
/// </summary>
public sealed class MsSqlFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public string ConnectionString { get; private set; } = string.Empty;

    public LibraryRepository Repository { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await DatabaseBootstrapper.InitializeAsync(_container.GetConnectionString());

        ConnectionString = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = DatabaseBootstrapper.DatabaseName
        }.ConnectionString;

        Repository = new LibraryRepository(ConnectionString);
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}
