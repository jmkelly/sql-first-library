using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Microsoft.Data.Sqlite;

namespace TheStacks.Dapper.Tests;

[CollectionDefinition("dapper-database", DisableParallelization = true)]
public sealed class DapperDatabaseCollection : ICollectionFixture<DapperApiFixture>
{
}

/// <summary>
/// Shared HTTP and SQLite fixture helpers. Each test inserts its own member
/// and book, so tests never depend on the seed row counts.
/// </summary>
public abstract class ApiTestBase
{
    private readonly DapperApiFixture _fixture;

    protected ApiTestBase(DapperApiFixture fixture)
    {
        _fixture = fixture;
        Client = fixture.Client;
    }

    protected HttpClient Client { get; }

    protected string ConnectionString => _fixture.ConnectionString;

    protected Task<HttpResponseMessage> BorrowAsync(int memberId, int bookId) =>
        Client.PostAsJsonAsync("/api/loans", new { memberId, bookId });

    protected Task<HttpResponseMessage> ReturnAsync(int loanId) =>
        Client.PostAsync($"/api/loans/{loanId}/return", content: null);

    protected Task<HttpResponseMessage> PayFinesAsync(int memberId) =>
        Client.PostAsync($"/api/members/{memberId}/pay-fines", content: null);

    protected async Task<JsonElement> GetJsonAsync(string url)
    {
        using var response = await Client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return await ReadJsonAsync(response);
    }

    protected static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();

        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException(
                $"Expected a JSON body but got none. Status: {(int)response.StatusCode}, " +
                $"content type: {response.Content.Headers.ContentType?.MediaType ?? "(none)"}.");
        }

        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    protected static JsonElement[] ReadArray(JsonElement element) =>
        element.EnumerateArray().Select(item => item.Clone()).ToArray();

    protected static async Task AssertErrorAsync(
        HttpResponseMessage response,
        HttpStatusCode statusCode,
        string message)
    {
        Assert.Equal(statusCode, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(message, body.GetProperty("error").GetString());
    }

    protected static async Task<int> BorrowedLoanIdAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        return body.GetProperty("LoanId").GetInt32();
    }

    protected async Task<int> CreateMemberAsync(bool isActive = true)
    {
        var suffix = Guid.NewGuid().ToString("N");

        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        await connection.ExecuteAsync(
            """
            INSERT INTO Members (FullName, Email, IsActive)
            VALUES (@FullName, @Email, @IsActive);
            """,
            new
            {
                FullName = $"Test Member {suffix}",
                Email = $"{suffix}@test.local",
                IsActive = isActive
            });

        return (int)await connection.ExecuteScalarAsync<long>("SELECT last_insert_rowid();");
    }

    protected async Task<int> CreateBookAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];

        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        await connection.ExecuteAsync(
            """
            INSERT INTO Books (Title, Author, Isbn, IsAvailable)
            VALUES (@Title, @Author, @Isbn, 1);
            """,
            new
            {
                Title = $"Test Book {suffix}",
                Author = "Test Author",
                Isbn = $"TEST-{suffix}"
            });

        return (int)await connection.ExecuteScalarAsync<long>("SELECT last_insert_rowid();");
    }

    /// <summary>
    /// Move a loan into the past by whole UTC dates. Using midnight of
    /// (today - daysLate) makes the day-boundary arithmetic deterministic.
    /// </summary>
    protected async Task BackdateLoanAsync(int loanId, int daysLate)
    {
        var dueAt = DateTime.UtcNow.Date.AddDays(-daysLate);
        var borrowedAt = dueAt.AddDays(-14);

        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();

        var affected = await connection.ExecuteAsync(
            """
            UPDATE Loans
            SET DueAt = @DueAt,
                BorrowedAt = @BorrowedAt
            WHERE LoanId = @LoanId;
            """,
            new
            {
                LoanId = loanId,
                DueAt = FormatUtc(dueAt),
                BorrowedAt = FormatUtc(borrowedAt)
            });

        Assert.Equal(1, affected);
    }

    private static string FormatUtc(DateTime value) =>
        value.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
}
