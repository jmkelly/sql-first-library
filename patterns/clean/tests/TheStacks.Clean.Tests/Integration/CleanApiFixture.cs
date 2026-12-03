using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using TheStacks.Clean.Web;

namespace TheStacks.Clean.Tests.Integration;

[CollectionDefinition("clean-api", DisableParallelization = true)]
public sealed class CleanApiCollection : ICollectionFixture<CleanApiFixture>
{
}

/// <summary>
/// One temporary SQLite file and one in-process web host for the integration
/// tests. Nothing here needs Docker or a database server.
/// </summary>
public sealed class CleanApiFixture : IAsyncLifetime
{
    private WebApplicationFactory<Program>? _factory;
    private string _directory = string.Empty;

    public HttpClient Client { get; private set; } = null!;

    public string ConnectionString { get; private set; } = string.Empty;

    public string DatabasePath { get; private set; } = string.Empty;

    public Task InitializeAsync()
    {
        _directory = Path.Combine(
            Path.GetTempPath(),
            "the-stacks-clean-tests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_directory);
        DatabasePath = Path.Combine(_directory, "StacksClean.db");
        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            DefaultTimeout = 30,
            ForeignKeys = true
        }.ToString();

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:StacksClean"] = ConnectionString
                    })));

        Client = _factory.CreateClient();
        Client.Timeout = TimeSpan.FromSeconds(60);

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();

        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        // Release pooled handles before deleting the temporary file.
        SqliteConnection.ClearAllPools();

        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // A leftover temp file is harmless; the OS cleans it up.
        }
    }

    public async Task<int> CreateMemberAsync(bool isActive = true)
    {
        var suffix = Guid.NewGuid().ToString("N");

        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO "Members" ("FullName", "Email", "IsActive", "JoinedAt")
            VALUES (@fullName, @email, @isActive, @joinedAt)
            RETURNING "MemberId";
            """;
        command.Parameters.AddWithValue("@fullName", $"Test Member {suffix}");
        command.Parameters.AddWithValue("@email", $"{suffix}@test.local");
        command.Parameters.AddWithValue("@isActive", isActive);
        command.Parameters.AddWithValue("@joinedAt", DateTime.UtcNow);

        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task<int> CreateBookAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];

        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO "Books" ("Title", "Author", "Isbn", "IsAvailable")
            VALUES (@title, @author, @isbn, 1)
            RETURNING "BookId";
            """;
        command.Parameters.AddWithValue("@title", $"Test Book {suffix}");
        command.Parameters.AddWithValue("@author", "Test Author");
        command.Parameters.AddWithValue("@isbn", $"TEST-{suffix}");

        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task MoveLoanIntoPastAsync(int loanId, int daysLate)
    {
        var now = DateTime.UtcNow;

        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE "Loans"
            SET "BorrowedAt" = @borrowedAt,
                "DueAt" = @dueAt
            WHERE "LoanId" = @loanId;
            """;
        command.Parameters.AddWithValue("@borrowedAt", now.AddDays(-(14 + daysLate)));
        command.Parameters.AddWithValue("@dueAt", now.AddDays(-daysLate));
        command.Parameters.AddWithValue("@loanId", loanId);

        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    public async Task<int> CountActiveLoansForBookAsync(int bookId)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*)
            FROM "Loans"
            WHERE "BookId" = @bookId AND "ReturnedAt" IS NULL;
            """;
        command.Parameters.AddWithValue("@bookId", bookId);

        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }
}
