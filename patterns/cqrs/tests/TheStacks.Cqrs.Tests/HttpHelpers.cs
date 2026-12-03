using System.Net.Http.Json;
using System.Text.Json;

namespace TheStacks.Cqrs.Tests;

internal static class HttpHelpers
{
    public static Task<HttpResponseMessage> BorrowAsync(
        this HttpClient client,
        int memberId,
        int bookId)
        => client.PostAsJsonAsync("/api/loans", new { memberId, bookId });

    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    public static async Task<JsonElement[]> ReadArrayAsync(this HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        return document.RootElement.EnumerateArray().Select(element => element.Clone()).ToArray();
    }

    public static async Task<string> ReadErrorAsync(this HttpResponseMessage response)
    {
        var body = await response.ReadJsonAsync();
        return body.GetProperty("error").GetString() ?? string.Empty;
    }
}
