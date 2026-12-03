using TheStacks.SqlFirst.Web.Data;
using TheStacks.Testing;

namespace TheStacks.SqlFirst.Tests;

/// <summary>
/// One SQLite file for the whole test run. Tests share the database,
/// so they run sequentially and isolate their data with unique members/books.
/// </summary>
public sealed class LibraryFixture : IAsyncLifetime
{
    private readonly SqliteFixture _database = new();

    public string ConnectionString => _database.ConnectionString;

    public LibraryRepository Repository { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await DatabaseBootstrapper.InitializeAsync(ConnectionString);
        Repository = new LibraryRepository(ConnectionString);
    }

    public Task DisposeAsync()
    {
        _database.Dispose();
        return Task.CompletedTask;
    }
}
