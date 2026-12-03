using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;

namespace TheStacks.SqlFirst.Tests;

[Collection("database")]
public sealed class ApiTests : IAsyncLifetime
{
    private readonly LibraryFixture _fixture;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public ApiTests(LibraryFixture fixture)
    {
        _fixture = fixture;
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:StacksSqlFirst"] = fixture.ConnectionString
                    })));
        _client = _factory.CreateClient();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task HealthAndMeta_DescribeThePattern()
    {
        using var health = JsonDocument.Parse(await _client.GetStringAsync("/api/health"));
        Assert.Equal("ok", health.RootElement.GetProperty("status").GetString());
        Assert.Equal("sql-first", health.RootElement.GetProperty("pattern").GetString());
        Assert.Equal("StacksSqlFirst", health.RootElement.GetProperty("database").GetString());

        using var meta = JsonDocument.Parse(await _client.GetStringAsync("/api/meta"));
        Assert.Equal("sql-first", meta.RootElement.GetProperty("slug").GetString());
        Assert.Equal(5081, meta.RootElement.GetProperty("port").GetInt32());
    }

    [Fact]
    public async Task Books_UsePascalCaseProperties()
    {
        using var books = JsonDocument.Parse(await _client.GetStringAsync("/api/books"));
        var first = Assert.Single(books.RootElement.EnumerateArray().Take(1));

        Assert.True(first.TryGetProperty("BookId", out _));
        Assert.True(first.TryGetProperty("Title", out _));
        Assert.True(first.TryGetProperty("IsAvailable", out _));
        Assert.False(first.TryGetProperty("bookId", out _));
    }

    [Fact]
    public async Task Borrow_ReturnsCreatedLoanAndMakesBookUnavailable()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();

        using var response = await _client.PostAsJsonAsync("/api/loans", new
        {
            memberId,
            bookId
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var loan = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(loan.RootElement.TryGetProperty("LoanId", out var loanId));
        Assert.True(loanId.GetInt32() > 0);
        Assert.Equal(memberId, loan.RootElement.GetProperty("MemberId").GetInt32());
        Assert.Equal(bookId, loan.RootElement.GetProperty("BookId").GetInt32());

        using var books = JsonDocument.Parse(await _client.GetStringAsync("/api/books"));
        var book = books.RootElement.EnumerateArray()
            .Single(candidate => candidate.GetProperty("BookId").GetInt32() == bookId);
        Assert.False(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task UnknownLoanReturn_Is404WithTheSqlMessage()
    {
        using var response = await _client.PostAsync("/api/loans/999999/return", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Loan not found.", error.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public async Task MalformedJson_Is400WithTheContractMessage()
    {
        using var content = new StringContent("{", Encoding.UTF8, "application/json");
        using var response = await _client.PostAsync("/api/loans", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Invalid request body.", error.RootElement.GetProperty("error").GetString());
    }

    private async Task<int> CreateMemberAsync()
    {
        var suffix = Guid.NewGuid().ToString("N");

        await using var connection = new SqliteConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Members (FullName, Email, IsActive)
            VALUES (@FullName, @Email, 1)
            RETURNING MemberId;
            """;
        command.Parameters.AddWithValue("@FullName", $"API Member {suffix}");
        command.Parameters.AddWithValue("@Email", $"{suffix}@api.local");
        return (int)(long)(await command.ExecuteScalarAsync())!;
    }

    private async Task<int> CreateBookAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];

        await using var connection = new SqliteConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Books (Title, Author, Isbn, IsAvailable)
            VALUES (@Title, @Author, @Isbn, 1)
            RETURNING BookId;
            """;
        command.Parameters.AddWithValue("@Title", $"API Book {suffix}");
        command.Parameters.AddWithValue("@Author", "API Author");
        command.Parameters.AddWithValue("@Isbn", $"API-{suffix}");
        return (int)(long)(await command.ExecuteScalarAsync())!;
    }
}
