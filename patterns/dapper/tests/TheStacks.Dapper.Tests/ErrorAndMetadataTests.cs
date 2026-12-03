using System.Net;
using System.Text;
using System.Text.Json;

namespace TheStacks.Dapper.Tests;

[Collection("dapper-database")]
public sealed class ErrorAndMetadataTests : ApiTestBase
{
    private const int UnknownId = int.MaxValue;

    public ErrorAndMetadataTests(DapperApiFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task UnknownMemberBorrow_Returns404()
    {
        var bookId = await CreateBookAsync();

        using var response = await BorrowAsync(UnknownId, bookId);

        await AssertErrorAsync(response, HttpStatusCode.NotFound, "Member not found.");
    }

    [Fact]
    public async Task UnknownBookBorrow_Returns404()
    {
        var memberId = await CreateMemberAsync();

        using var response = await BorrowAsync(memberId, UnknownId);

        await AssertErrorAsync(response, HttpStatusCode.NotFound, "Book not found.");
    }

    [Fact]
    public async Task UnknownLoanReturn_Returns404()
    {
        using var response = await ReturnAsync(UnknownId);

        await AssertErrorAsync(response, HttpStatusCode.NotFound, "Loan not found.");
    }

    [Fact]
    public async Task UnknownMemberPayFines_Returns404()
    {
        using var response = await PayFinesAsync(UnknownId);

        await AssertErrorAsync(response, HttpStatusCode.NotFound, "Member not found.");
    }

    [Fact]
    public async Task MalformedJsonBody_Returns400WithDocumentedMessage()
    {
        using var content = new StringContent("{\"memberId\": 1,", Encoding.UTF8, "application/json");
        using var response = await Client.PostAsync("/api/loans", content);

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "Invalid request body.");
    }

    [Fact]
    public async Task RootMetaAndHealth_ReturnTheContract()
    {
        var root = await GetJsonAsync("/");
        Assert.Equal(new[] { "pattern", "hub" }, root.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal("dapper", root.GetProperty("pattern").GetString());
        Assert.Equal("http://localhost:5080/?pattern=dapper", root.GetProperty("hub").GetString());

        var meta = await GetJsonAsync("/api/meta");
        Assert.Equal(
            new[] { "slug", "name", "family", "port", "tagline", "database", "source" },
            meta.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal("dapper", meta.GetProperty("slug").GetString());
        Assert.Equal("Dapper", meta.GetProperty("name").GetString());
        Assert.Equal("Micro-ORM", meta.GetProperty("family").GetString());
        Assert.Equal(5082, meta.GetProperty("port").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(meta.GetProperty("tagline").GetString()));
        Assert.Equal("StacksDapper", meta.GetProperty("database").GetString());
        Assert.Equal("patterns/dapper", meta.GetProperty("source").GetString());

        var health = await GetJsonAsync("/api/health");
        Assert.Equal(
            new[] { "status", "database", "pattern" },
            health.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal("ok", health.GetProperty("status").GetString());
        Assert.Equal("StacksDapper", health.GetProperty("database").GetString());
        Assert.Equal("dapper", health.GetProperty("pattern").GetString());
    }

    [Fact]
    public async Task ErrorBodies_UseLowercaseErrorPropertyOnly()
    {
        using var response = await BorrowAsync(UnknownId, UnknownId);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.Equal(new[] { "error" }, body.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal("Member not found.", body.GetProperty("error").GetString());
    }
}
