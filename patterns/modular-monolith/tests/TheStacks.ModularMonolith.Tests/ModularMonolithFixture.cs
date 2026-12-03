using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using TheStacks.ModularMonolith.Web;

namespace TheStacks.ModularMonolith.Tests;

/// <summary>
/// One temporary SQLite file and one in-process API for the test run. No
/// Docker or SQL Server is involved; disposing the fixture removes the file.
/// </summary>
public sealed class ModularMonolithFixture : IAsyncLifetime
{
    private WebApplicationFactory<Program>? _factory;
    private string _temporaryDirectory = string.Empty;

    public HttpClient Client { get; private set; } = null!;

    public WebApplicationFactory<Program> Factory =>
        _factory ?? throw new InvalidOperationException("The test host has not started.");

    public string DatabasePath { get; private set; } = string.Empty;

    public string DatabaseName => DatabaseHost.LogicalName;

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        _temporaryDirectory = Path.Combine(
            Path.GetTempPath(),
            "the-stacks-modular-monolith-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_temporaryDirectory);

        DatabasePath = Path.Combine(
            _temporaryDirectory,
            $"StacksModularMonolithTests_{Guid.NewGuid():N}.db");

        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath
        }.ToString();

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, configuration) =>
                {
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:StacksModularMonolith"] = ConnectionString
                        });
                });
            });

        Client = _factory.CreateClient();

        // Force startup now so the tables and seed rows exist before a test
        // inserts fixture rows directly.
        using var health = await Client.GetAsync("/api/health");
        if (!health.IsSuccessStatusCode)
        {
            var body = await health.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                $"The API did not start. {health.StatusCode}: {body}");
        }
    }

    public async Task DisposeAsync()
    {
        Client?.Dispose();

        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        SqliteConnection.ClearAllPools();

        DeleteIfExists(DatabasePath);
        DeleteIfExists(DatabasePath + "-wal");
        DeleteIfExists(DatabasePath + "-shm");

        if (!string.IsNullOrWhiteSpace(_temporaryDirectory) &&
            Directory.Exists(_temporaryDirectory))
        {
            Directory.Delete(_temporaryDirectory, recursive: true);
        }
    }

    public async Task<int> CreateMemberAsync(bool isActive = true)
    {
        var suffix = Guid.NewGuid().ToString("N");

        return await ExecuteScalarIntAsync(
            """
            INSERT INTO MembershipMembers (FullName, Email, IsActive, JoinedAt)
            VALUES (@FullName, @Email, @IsActive, @JoinedAt)
            RETURNING MemberId;
            """,
            ("@FullName", $"Test Member {suffix}"),
            ("@Email", $"{suffix}@test.local"),
            ("@IsActive", isActive),
            ("@JoinedAt", DateTime.UtcNow));
    }

    public async Task<int> CreateBookAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];

        return await ExecuteScalarIntAsync(
            """
            INSERT INTO CatalogBooks (Title, Author, Isbn, IsAvailable)
            VALUES (@Title, @Author, @Isbn, 1)
            RETURNING BookId;
            """,
            ("@Title", $"Test Book {suffix}"),
            ("@Author", "Test Author"),
            ("@Isbn", $"TEST-{suffix}"));
    }

    public async Task MoveLoanIntoPastAsync(int loanId, int daysLate)
    {
        var affected = await ExecuteNonQueryAsync(
            """
            UPDATE LendingLoans
            SET BorrowedAt = datetime('now', @BorrowedOffset),
                DueAt = datetime('now', @DueOffset)
            WHERE LoanId = @LoanId;
            """,
            ("@LoanId", loanId),
            ("@BorrowedOffset", $"-{daysLate + 14} days"),
            ("@DueOffset", $"-{daysLate} days"));

        Assert.Equal(1, affected);
    }

    public async Task SetBookAvailableAsync(int bookId, bool isAvailable)
    {
        var affected = await ExecuteNonQueryAsync(
            "UPDATE CatalogBooks SET IsAvailable = @IsAvailable WHERE BookId = @BookId;",
            ("@BookId", bookId),
            ("@IsAvailable", isAvailable));

        Assert.Equal(1, affected);
    }

    public Task<int> CountActiveLoansForBookAsync(int bookId) =>
        ExecuteScalarIntAsync(
            "SELECT COUNT(*) FROM LendingLoans WHERE BookId = @BookId AND ReturnedAt IS NULL;",
            ("@BookId", bookId));

    public Task<int> CountActiveLoansForMemberAsync(int memberId) =>
        ExecuteScalarIntAsync(
            "SELECT COUNT(*) FROM LendingLoans WHERE MemberId = @MemberId AND ReturnedAt IS NULL;",
            ("@MemberId", memberId));

    public async Task<IReadOnlyList<string>> GetTablesAsync()
    {
        var tables = new List<string>();

        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT name
            FROM sqlite_master
            WHERE type = 'table' AND name NOT LIKE 'sqlite_%'
            ORDER BY name;
            """;

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }

    public Task<int> CountTablesWithForeignKeysAsync() =>
        ExecuteScalarIntAsync(
            """
            SELECT COUNT(*)
            FROM sqlite_master
            WHERE type = 'table'
              AND name NOT LIKE 'sqlite_%'
              AND sql LIKE '%REFERENCES%';
            """);

    public Task<int> CountActiveLoanIndexesAsync() =>
        ExecuteScalarIntAsync(
            """
            SELECT COUNT(*)
            FROM sqlite_master
            WHERE type = 'index'
              AND name = 'UX_LendingLoans_ActiveBook'
              AND sql LIKE '%WHERE%';
            """);

    private static void DeleteIfExists(string path)
    {
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private async Task<int> ExecuteScalarIntAsync(
        string sql,
        params (string Name, object Value)[] parameters) =>
        Convert.ToInt32(await ExecuteScalarAsync(sql, parameters));

    private async Task<object?> ExecuteScalarAsync(
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return await command.ExecuteScalarAsync();
    }

    private async Task<int> ExecuteNonQueryAsync(
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return await command.ExecuteNonQueryAsync();
    }
}

[CollectionDefinition("api", DisableParallelization = true)]
public sealed class ApiCollection : ICollectionFixture<ModularMonolithFixture>
{
}
