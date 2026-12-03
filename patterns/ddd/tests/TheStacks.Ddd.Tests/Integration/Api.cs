using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace TheStacks.Ddd.Tests.Integration;

internal static class Api
{
    public static Task<HttpResponseMessage> BorrowAsync(
        HttpClient client,
        int memberId,
        int bookId) =>
        client.PostAsJsonAsync("/api/loans", new { memberId, bookId });

    public static async Task<int> BorrowAndGetIdAsync(
        HttpClient client,
        int memberId,
        int bookId)
    {
        using var response = await BorrowAsync(client, memberId, bookId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await ReadJsonAsync(response);
        return body.GetProperty("LoanId").GetInt32();
    }

    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    public static async Task<JsonElement> GetJsonAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadJsonAsync(response);
    }

    public static async Task<JsonElement[]> GetArrayAsync(HttpClient client, string path)
    {
        var root = await GetJsonAsync(client, path);
        return root.EnumerateArray().Select(element => element.Clone()).ToArray();
    }

    public static async Task<JsonElement> FindBookAsync(HttpClient client, int bookId)
    {
        var books = await GetArrayAsync(client, "/api/books");
        return Assert.Single(books, book => book.GetProperty("BookId").GetInt32() == bookId);
    }

    public static async Task<JsonElement> FindMemberAsync(HttpClient client, int memberId)
    {
        var members = await GetArrayAsync(client, "/api/members");
        return Assert.Single(members, member => member.GetProperty("MemberId").GetInt32() == memberId);
    }

    public static async Task<JsonElement> FindLoanAsync(HttpClient client, int memberId, int loanId)
    {
        var loans = await GetArrayAsync(client, $"/api/loans?memberId={memberId}");
        return Assert.Single(loans, loan => loan.GetProperty("LoanId").GetInt32() == loanId);
    }

    public static StringContent MalformedJson() =>
        new("{\"memberId\":", Encoding.UTF8, "application/json");

    public static async Task AssertErrorAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedMessage)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(expectedMessage, body.GetProperty("error").GetString());
    }
}
