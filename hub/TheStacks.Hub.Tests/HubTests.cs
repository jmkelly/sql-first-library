using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using TheStacks.Hub;

namespace TheStacks.Hub.Tests;

public sealed class HubTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public HubTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task PatternCatalogue_HasTenUniquePatterns()
    {
        var patterns = await _client.GetFromJsonAsync<List<PatternInfo>>("/api/patterns");

        Assert.NotNull(patterns);
        Assert.Equal(10, patterns.Count);
        Assert.Equal(10, patterns.Select(pattern => pattern.Slug).Distinct().Count());
        Assert.Equal(10, patterns.Select(pattern => pattern.Port).Distinct().Count());
        Assert.Contains(patterns, pattern => pattern.Slug == "sql-first" && pattern.Port == 5081);
        Assert.Contains(patterns, pattern => pattern.Slug == "event-sourcing" && pattern.Port == 5089);
    }

    [Fact]
    public async Task UnknownPattern_ReturnsNotFound()
    {
        var response = await _client.GetAsync("/proxy/not-a-pattern/books");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Ui_ContainsThePatternSelector()
    {
        var html = await _client.GetStringAsync("/");

        Assert.Contains("id=\"pattern-select\"", html);
        Assert.Contains("/api/patterns", html);
        Assert.Contains("/proxy/", html);
    }

    [Fact]
    public async Task Health_ReportsTheHub()
    {
        var response = await _client.GetAsync("/api/health");

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"hub\":\"the-stacks\"", body);
    }
}
