using Microsoft.Data.SqlClient;
using TheStacks.SqlFirst.Web.Data;
using TheStacks.Testing;

namespace TheStacks.SqlFirst.Tests;

/// <summary>
/// One SQL Server for the whole test run. Tests share the database,
/// so they run sequentially and isolate their data with unique members/books.
/// </summary>
public sealed class MsSqlFixture : IAsyncLifetime
{
    private readonly SqlServerFixture _server = new();

    public string ConnectionString { get; private set; } = string.Empty;

    public LibraryRepository Repository { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _server.InitializeAsync();
        await DatabaseBootstrapper.InitializeAsync(_server.AdminConnectionString);

        ConnectionString = new SqlConnectionStringBuilder(_server.AdminConnectionString)
        {
            InitialCatalog = DatabaseBootstrapper.DatabaseName
        }.ConnectionString;

        Repository = new LibraryRepository(ConnectionString);
    }

    public Task DisposeAsync() => _server.DisposeAsync();
}
