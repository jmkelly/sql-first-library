using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TheStacks.ModularMonolith.Tests;

public abstract class ApiTestBase
{
    protected ApiTestBase(ModularMonolithFixture fixture)
    {
        Fixture = fixture;
    }

    protected ModularMonolithFixture Fixture { get; }

    protected HttpClient Client => Fixture.Client;

    protected async Task<JsonElement> GetJsonAsync(string url)
    {
        using var response = await Client.GetAsync(url);
        Assert.True(
            response.IsSuccessStatusCode,
            $"GET {url} returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        return await ReadJsonAsync(response);
    }

    protected async Task<JsonElement[]> GetArrayAsync(string url)
    {
        var json = await GetJsonAsync(url);
        return json.EnumerateArray().Select(element => element.Clone()).ToArray();
    }

    protected async Task<JsonElement> GetBookAsync(int bookId)
    {
        var books = await GetArrayAsync("/api/books");
        return Assert.Single(books, book => book.GetProperty("BookId").GetInt32() == bookId);
    }

    protected async Task<JsonElement> GetMemberAsync(int memberId)
    {
        var members = await GetArrayAsync("/api/members");
        return Assert.Single(members, member => member.GetProperty("MemberId").GetInt32() == memberId);
    }

    protected async Task<JsonElement[]> GetLoansAsync(int? memberId = null)
    {
        var url = memberId is null ? "/api/loans" : $"/api/loans?memberId={memberId}";
        return await GetArrayAsync(url);
    }

    protected Task<HttpResponseMessage> PostBorrowAsync(int memberId, int bookId) =>
        Client.PostAsJsonAsync("/api/loans", new { memberId, bookId });

    protected async Task<JsonElement> BorrowAsync(int memberId, int bookId)
    {
        using var response = await PostBorrowAsync(memberId, bookId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadJsonAsync(response);
    }

    protected Task<HttpResponseMessage> PostReturnAsync(int loanId) =>
        Client.PostAsync($"/api/loans/{loanId}/return", content: null);

    protected Task<HttpResponseMessage> PostPayFinesAsync(int memberId) =>
        Client.PostAsync($"/api/members/{memberId}/pay-fines", content: null);

    protected static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    protected static async Task<JsonElement> AssertErrorAsync(
        HttpResponseMessage response,
        HttpStatusCode statusCode,
        string message)
    {
        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        var body = await ReadJsonAsync(response);
        Assert.Equal(message, body.GetProperty("error").GetString());
        return body;
    }
}
