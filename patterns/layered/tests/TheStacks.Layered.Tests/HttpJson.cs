using System.Net;
using System.Text.Json;

namespace TheStacks.Layered.Tests;

internal static class HttpJson
{
    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    public static async Task AssertErrorAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedMessage)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        var json = await ReadAsync(response);
        Assert.Equal(expectedMessage, json.GetProperty("error").GetString());
    }
}
