using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace TheStacks.EfCore.Tests;

/// <summary>
/// One API host and one temporary SQLite file for the whole test run. Tests
/// share the file and isolate their data with unique members and books. The
/// directory is deleted when the fixture shuts down.
/// </summary>
public sealed class SqliteFixture : IAsyncLifetime
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "the-stacks-ef-core-tests",
        Guid.NewGuid().ToString("N"));

    private ApiFactory? _factory;

    public HttpClient Client { get; private set; } = null!;

    public WebApplicationFactory<Program> Factory =>
        _factory ?? throw new InvalidOperationException("The API host has not started.");

    public Task InitializeAsync()
    {
        Directory.CreateDirectory(_directory);
        var databasePath = Path.Combine(_directory, "StacksEfCore.db");

        _factory = new ApiFactory($"Data Source={databasePath};Foreign Keys=True");
        Client = _factory.CreateClient();

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (Client is not null)
        {
            Client.Dispose();
        }

        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private sealed class ApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _connectionString;

        public ApiFactory(string connectionString)
        {
            _connectionString = connectionString;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:StacksEfCore"] = _connectionString
                });
            });
        }
    }
}
