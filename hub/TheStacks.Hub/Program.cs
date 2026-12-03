using System.Net;
using TheStacks.Hub;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient("patterns", client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    hub = "the-stacks",
    patterns = PatternCatalog.All.Count
}));

app.MapGet("/api/patterns", () => Results.Ok(PatternCatalog.All));

// The front door proxies /proxy/{slug}/... to the selected backing API so the
// browser never needs CORS and every pattern keeps a clean /api surface.
app.Map("/proxy/{slug}/{**path}", async (
    string slug,
    string? path,
    HttpContext context,
    IHttpClientFactory httpClientFactory,
    ILogger<Program> logger) =>
{
    var pattern = PatternCatalog.All.FirstOrDefault(candidate => candidate.Slug == slug);
    if (pattern is null)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        await context.Response.WriteAsJsonAsync(new { error = $"Unknown pattern '{slug}'." });
        return;
    }

    var query = context.Request.QueryString.Value ?? string.Empty;
    var target = $"http://127.0.0.1:{pattern.Port}/api/{path}{query}";

    using var request = new HttpRequestMessage(new HttpMethod(context.Request.Method), target);

    if (context.Request.ContentLength is > 0
        || context.Request.Headers.ContainsKey("Transfer-Encoding"))
    {
        request.Content = new StreamContent(context.Request.Body);
        if (!string.IsNullOrEmpty(context.Request.ContentType))
        {
            request.Content.Headers.TryAddWithoutValidation("Content-Type", context.Request.ContentType);
        }
    }

    foreach (var header in context.Request.Headers)
    {
        if (header.Key.Equals("Host", StringComparison.OrdinalIgnoreCase)
            || header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)
            || header.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase)
            || header.Key.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase)
            || header.Key.Equals("Accept-Encoding", StringComparison.OrdinalIgnoreCase))
        {
            continue;
        }

        request.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
    }

    try
    {
        var client = httpClientFactory.CreateClient("patterns");
        using var response = await client.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            context.RequestAborted);

        context.Response.StatusCode = (int)response.StatusCode;
        context.Response.ContentType = response.Content.Headers.ContentType?.ToString()
            ?? "application/json";

        await response.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
    }
    catch (HttpRequestException ex)
    {
        logger.LogWarning(ex, "Pattern {Pattern} is not reachable on port {Port}.", slug, pattern.Port);
        context.Response.StatusCode = (int)HttpStatusCode.BadGateway;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            error = $"The {pattern.Name} backend is not running on port {pattern.Port}."
        });
    }
    catch (TaskCanceledException) when (!context.RequestAborted.IsCancellationRequested)
    {
        context.Response.StatusCode = (int)HttpStatusCode.GatewayTimeout;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            error = $"The {pattern.Name} backend did not respond in time."
        });
    }
});

app.Run();

public partial class Program;
