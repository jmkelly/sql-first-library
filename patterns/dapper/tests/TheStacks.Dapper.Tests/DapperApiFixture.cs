using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using TheStacks.Dapper.Web.Data;

namespace TheStacks.Dapper.Tests;

/// <summary>
/// One web host and one temporary SQLite file for the whole test run.
/// No database server and no Docker are involved.
/// </summary>
public sealed class DapperApiFixture : IAsyncLifetime
{
    private string _databaseDirectory = string.Empty;

    public string ConnectionString { get; private set; } = string.Empty;

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public HttpClient Client { get; private set; } = null!;

    public Task InitializeAsync()
    {
        _databaseDirectory = Path.Combine(
            Path.GetTempPath(),
            "the-stacks-dapper-tests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_databaseDirectory);

        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(_databaseDirectory, DatabaseBootstrapper.DatabaseFileName),
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();

        Factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureAppConfiguration((_, configuration) =>
                {
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:StacksDapper"] = ConnectionString
                    });
                });
            });

        // Creating the client starts the app, which creates and seeds the file.
        Client = Factory.CreateClient();

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();

        SqliteConnection.ClearAllPools();

        try
        {
            Directory.Delete(_databaseDirectory, recursive: true);
        }
        catch (IOException)
        {
            // A leftover temp directory is harmless.
        }
        catch (UnauthorizedAccessException)
        {
            // A leftover temp directory is harmless.
        }
    }
}
