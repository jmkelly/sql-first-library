using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using TheStacks.VerticalSlice.Web.Infrastructure;

namespace TheStacks.VerticalSlice.Tests;

/// <summary>
/// One API host backed by a temporary SQLite file for the test run. No server and
/// no shared database: the file is created on start and removed on dispose.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private WebApplicationFactory<Program>? _factory;
    private string _directory = string.Empty;

    public HttpClient Client { get; private set; } = null!;

    public string ConnectionString { get; private set; } = string.Empty;

    public Task InitializeAsync()
    {
        _directory = Path.Combine(
            Path.GetTempPath(),
            "the-stacks-vertical-slice-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);

        var databasePath = Path.Combine(_directory, DatabaseBootstrapper.DatabaseFileName);
        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            DefaultTimeout = 30,
            Pooling = true
        }.ConnectionString;

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureAppConfiguration((_, configuration) =>
                {
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:StacksVerticalSlice"] = ConnectionString
                    });
                });
            });

        Client = _factory.CreateClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();

        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        SqliteConnection.ClearAllPools();

        if (Directory.Exists(_directory))
        {
            try
            {
                Directory.Delete(_directory, recursive: true);
            }
            catch (IOException)
            {
                // A held WAL file is harmless; the OS cleans the temp directory later.
            }
        }
    }
}
