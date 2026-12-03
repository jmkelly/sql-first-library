using System.Net.Http.Json;
using System.Text.Json;

namespace TheStacks.Clean.Tests.Integration;

internal static class ApiTestHelpers
{
    public static async Task<JsonElement> ReadObjectAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    public static async Task<JsonElement[]> ReadArrayAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement
            .EnumerateArray()
            .Select(element => element.Clone())
            .ToArray();
    }

    public static async Task<JsonElement> GetObjectAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        return await ReadObjectAsync(response);
    }

    public static async Task<JsonElement[]> GetArrayAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        return await ReadArrayAsync(response);
    }

    public static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        var body = await ReadObjectAsync(response);
        Assert.True(body.TryGetProperty("error", out var error), "Error body must use the lowercase 'error' property.");
        return error.GetString()!;
    }

    public static Task<HttpResponseMessage> PostBorrowAsync(
        HttpClient client,
        int memberId,
        int bookId) =>
        client.PostAsJsonAsync("/api/loans", new { memberId, bookId });

    public static async Task<int> BorrowAsync(HttpClient client, int memberId, int bookId)
    {
        using var response = await PostBorrowAsync(client, memberId, bookId);
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);

        var body = await ReadObjectAsync(response);
        return body.GetProperty("LoanId").GetInt32();
    }

    public static JsonElement FindById(JsonElement[] items, string idProperty, int id) =>
        Assert.Single(items, item => item.GetProperty(idProperty).GetInt32() == id);
}
