using System.Data;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TheStacks.VerticalSlice.Tests;

[CollectionDefinition("api", DisableParallelization = true)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
}

/// <summary>
/// Shared HTTP and fixture-data helpers. Every test creates its own members and
/// books, so tests stay independent even though they share one seeded database file.
/// </summary>
public abstract class ContractTestBase(ApiFixture fixture)
{
    protected HttpClient Client { get; } = fixture.Client;

    protected string ConnectionString { get; } = fixture.ConnectionString;

    protected Task<HttpResponseMessage> BorrowAsync(int memberId, int bookId) =>
        Client.PostAsJsonAsync("/api/loans", new { memberId, bookId });

    protected Task<HttpResponseMessage> ReturnAsync(int loanId) =>
        Client.PostAsync($"/api/loans/{loanId}/return", content: null);

    protected Task<HttpResponseMessage> PayFinesAsync(int memberId) =>
        Client.PostAsync($"/api/members/{memberId}/pay-fines", content: null);

    protected async Task<JsonElement> GetJsonAsync(string path)
    {
        var response = await Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadJsonAsync(response);
    }

    protected static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        var payload = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(payload);
        return document.RootElement.Clone();
    }

    protected static async Task AssertErrorAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedMessage)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        var error = await ReadJsonAsync(response);
        Assert.Equal(expectedMessage, error.GetProperty("error").GetString());
    }

    protected static string[] PropertyNames(JsonElement element) =>
        element.EnumerateObject().Select(property => property.Name).ToArray();

    protected static void AssertPropertyNames(JsonElement element, params string[] expected)
    {
        Assert.Equal(
            expected.OrderBy(name => name, StringComparer.Ordinal),
            PropertyNames(element).OrderBy(name => name, StringComparer.Ordinal));
    }

    protected async Task<SqliteConnection> OpenConnectionAsync()
    {
        var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    protected async Task<int> CreateMemberAsync(bool isActive = true)
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];

        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Members (FullName, Email, IsActive)
            VALUES (@FullName, @Email, @IsActive);
            SELECT last_insert_rowid();
            """;
        command.Parameters.Add("@FullName", SqliteType.Text).Value =
            $"Test Member {suffix}";
        command.Parameters.Add("@Email", SqliteType.Text).Value =
            $"{suffix}@test.local";
        command.Parameters.Add("@IsActive", SqliteType.Integer).Value = isActive ? 1 : 0;

        return checked((int)(long)(await command.ExecuteScalarAsync())!);
    }

    protected async Task<int> CreateBookAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];

        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Books (Title, Author, Isbn, IsAvailable)
            VALUES (@Title, @Author, @Isbn, 1);
            SELECT last_insert_rowid();
            """;
        command.Parameters.Add("@Title", SqliteType.Text).Value =
            $"Test Book {suffix}";
        command.Parameters.Add("@Author", SqliteType.Text).Value = "Test Author";
        command.Parameters.Add("@Isbn", SqliteType.Text).Value = $"TEST-{suffix}";

        return checked((int)(long)(await command.ExecuteScalarAsync())!);
    }

    protected async Task MoveLoanIntoPastAsync(int loanId, int daysLate)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Loans
            SET BorrowedAt = strftime(
                    '%Y-%m-%dT%H:%M:%fZ',
                    'now',
                    '-' || @DaysLate || ' days',
                    '-1 minute',
                    '-14 days'),
                DueAt = strftime(
                    '%Y-%m-%dT%H:%M:%fZ',
                    'now',
                    '-' || @DaysLate || ' days',
                    '-1 minute')
            WHERE LoanId = @LoanId;
            """;
        command.Parameters.Add("@LoanId", SqliteType.Integer).Value = loanId;
        command.Parameters.Add("@DaysLate", SqliteType.Integer).Value = daysLate;

        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    protected async Task<int> CountActiveLoansAsync(int bookId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*)
            FROM Loans
            WHERE BookId = @BookId
              AND ReturnedAt IS NULL;
            """;
        command.Parameters.Add("@BookId", SqliteType.Integer).Value = bookId;

        return checked((int)(long)(await command.ExecuteScalarAsync())!);
    }
}
