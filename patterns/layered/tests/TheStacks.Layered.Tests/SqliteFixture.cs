using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using TheStacks.Layered.Application.Services;
using TheStacks.Layered.Infrastructure.Persistence;

namespace TheStacks.Layered.Tests;

/// <summary>
/// One temporary SQLite database for the whole test run. Tests share the file,
/// so they run sequentially and isolate their data with unique members/books.
/// The app is started through WebApplicationFactory so every test uses the real
/// controller -> service -> repository path.
/// </summary>
public sealed class SqliteFixture : IAsyncLifetime
{
    private WebApplicationFactory<global::Program> _factory = null!;
    private string _databaseDirectory = string.Empty;
    private string? _previousConnectionString;

    public HttpClient Client { get; private set; } = null!;

    public IServiceProvider Services => _factory.Services;

    public async Task InitializeAsync()
    {
        _databaseDirectory = Path.Combine(
            Path.GetTempPath(),
            "the-stacks-layered-tests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_databaseDirectory);

        var databasePath = Path.Combine(_databaseDirectory, "StacksLayered.db");
        var connectionString = SqliteDatabase.CreateConnectionString(databasePath);

        // The app resolves its connection string during Program startup.
        _previousConnectionString = Environment.GetEnvironmentVariable(
            "STACKS_CONNECTION_STRING");
        Environment.SetEnvironmentVariable(
            "STACKS_CONNECTION_STRING",
            connectionString);

        _factory = new WebApplicationFactory<global::Program>();
        Client = _factory.CreateClient();

        using var response = await Client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public async Task<T> WithDbAsync<T>(Func<LibraryDbContext, Task<T>> action)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        return await action(db);
    }

    public async Task WithDbAsync(Func<LibraryDbContext, Task> action)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        await action(db);
    }

    public async Task<T> WithServiceAsync<T>(Func<ILibraryService, Task<T>> action)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ILibraryService>();
        return await action(service);
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();

        SqliteConnection.ClearAllPools();
        Environment.SetEnvironmentVariable(
            "STACKS_CONNECTION_STRING",
            _previousConnectionString);

        try
        {
            Directory.Delete(_databaseDirectory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort: a failed cleanup must not hide test results.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
