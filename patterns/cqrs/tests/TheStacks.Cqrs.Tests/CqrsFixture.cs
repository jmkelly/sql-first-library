using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace TheStacks.Cqrs.Tests;

[CollectionDefinition("cqrs-database", DisableParallelization = true)]
public sealed class CqrsDatabaseCollection : ICollectionFixture<CqrsFixture>
{
}

/// <summary>
/// Starts the real web application against a temporary SQLite file. No Docker,
/// no server: each test run gets its own database file and the fixture deletes
/// it afterwards. Tests add unique members/books and never depend on each
/// other's rows.
/// </summary>
public sealed class CqrsFixture : IAsyncLifetime
{
    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"stacks-cqrs-tests-{Guid.NewGuid():N}.db");

    private WebApplicationFactory<Program>? _factory;

    public HttpClient Client { get; private set; } = null!;

    public string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = _databasePath,
        Pooling = true
    }.ToString();

    public Task InitializeAsync()
    {
        Environment.SetEnvironmentVariable("Database__Path", _databasePath);

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Development"));

        Client = _factory.CreateClient();

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        Client?.Dispose();

        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        SqliteConnection.ClearAllPools();
        Environment.SetEnvironmentVariable("Database__Path", null);

        foreach (var suffix in new[] { string.Empty, "-wal", "-shm" })
        {
            var path = _databasePath + suffix;
            if (File.Exists(path))
            {
                try
                {
                    File.Delete(path);
                }
                catch (IOException)
                {
                    // Best effort; the temp directory cleans up eventually.
                }
            }
        }
    }

    public async Task<int> CreateMemberAsync(bool isActive = true)
    {
        var suffix = Guid.NewGuid().ToString("N");

        return await ExecuteScalarIntAsync(
            """
            INSERT INTO Members (FullName, Email, IsActive, JoinedAt)
            VALUES ($FullName, $Email, $IsActive, $JoinedAt)
            RETURNING MemberId;
            """,
            command =>
            {
                command.Parameters.AddWithValue("$FullName", $"Test Member {suffix}");
                command.Parameters.AddWithValue("$Email", $"{suffix}@test.local");
                command.Parameters.AddWithValue("$IsActive", isActive ? 1 : 0);
                command.Parameters.AddWithValue("$JoinedAt", DateTime.UtcNow);
            });
    }

    public async Task<int> CreateBookAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];

        return await ExecuteScalarIntAsync(
            """
            INSERT INTO Books (Title, Author, Isbn, IsAvailable)
            VALUES ($Title, $Author, $Isbn, 1)
            RETURNING BookId;
            """,
            command =>
            {
                command.Parameters.AddWithValue("$Title", $"Test Book {suffix}");
                command.Parameters.AddWithValue("$Author", "Test Author");
                command.Parameters.AddWithValue("$Isbn", $"TEST-{suffix}");
            });
    }

    public async Task MoveLoanIntoPastAsync(int loanId, int daysLate)
    {
        var now = DateTime.UtcNow;
        var anchor = new DateTime(
            now.Ticks - (now.Ticks % TimeSpan.TicksPerSecond),
            DateTimeKind.Utc);

        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Loans
            SET BorrowedAt = $BorrowedAt,
                DueAt = $DueAt
            WHERE LoanId = $LoanId;
            """;
        command.Parameters.AddWithValue("$BorrowedAt", anchor.AddDays(-(daysLate + 14)));
        command.Parameters.AddWithValue("$DueAt", anchor.AddDays(-daysLate));
        command.Parameters.AddWithValue("$LoanId", loanId);

        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    public async Task<int> GetActiveLoanCountAsync(int bookId)
    {
        return await ScalarAsync(
            "SELECT COUNT(*) FROM Loans WHERE BookId = $BookId AND ReturnedAt IS NULL;",
            command => command.Parameters.AddWithValue("$BookId", bookId));
    }

    public async Task<int> ScalarAsync(string sql, Action<SqliteCommand>? configure = null)
        => await ExecuteScalarIntAsync(sql, configure);

    public async Task<string> ScalarStringAsync(
        string sql,
        Action<SqliteCommand>? configure = null)
        => (string?)await ExecuteScalarObjectAsync(sql, configure) ?? string.Empty;

    private async Task<int> ExecuteScalarIntAsync(
        string sql,
        Action<SqliteCommand>? configure)
    {
        return Convert.ToInt32(await ExecuteScalarObjectAsync(sql, configure));
    }

    private async Task<object?> ExecuteScalarObjectAsync(
        string sql,
        Action<SqliteCommand>? configure)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        configure?.Invoke(command);

        return await command.ExecuteScalarAsync();
    }
}
