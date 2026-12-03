using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheStacks.EfCore.Web.Data;
using TheStacks.EfCore.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// The shared UI reads PascalCase names. Keep them exactly as the contract lists.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = null;
    options.SerializerOptions.DictionaryKeyPolicy = null;
});

builder.Services.AddSingleton<DatabaseHost>();
builder.Services.AddDbContext<LibraryDbContext>((services, options) =>
    options.UseSqlite(services.GetRequiredService<DatabaseHost>().ConnectionString));
builder.Services.AddScoped<LibraryService>();

var app = builder.Build();

// Create/seed the SQLite file idempotently.
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
    await DatabaseInitializer.InitializeAsync(db);
}

// One JSON error shape for rules, missing rows, malformed bodies and surprises.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (LibraryException exception) when (!context.Response.HasStarted)
    {
        context.Response.Clear();
        context.Response.StatusCode = exception.StatusCode;
        await context.Response.WriteAsJsonAsync(new { error = exception.Message });
    }
    catch (BadHttpRequestException) when (!context.Response.HasStarted)
    {
        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { error = "Invalid request body." });
    }
    catch (System.Text.Json.JsonException) when (!context.Response.HasStarted)
    {
        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { error = "Invalid request body." });
    }
    catch (Exception exception) when (!context.Response.HasStarted)
    {
        app.Logger.LogError(
            exception,
            "Unhandled exception while processing {Path}.",
            context.Request.Path);

        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new
        {
            error = "An unexpected error occurred."
        });
    }
});

app.MapGet("/", () => Results.Ok(new
{
    pattern = "ef-core",
    hub = "http://localhost:5080/?pattern=ef-core"
}));

app.MapGet("/api/meta", () => Results.Ok(new
{
    slug = "ef-core",
    name = "EF Core",
    family = "ORM-first",
    port = 5083,
    tagline = "A model, mapped and tracked.",
    database = DatabaseInitializer.DatabaseName,
    source = "patterns/ef-core"
}));

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    database = DatabaseInitializer.DatabaseName,
    pattern = "ef-core"
}));

app.MapGet("/api/books", async (
    LibraryService service,
    CancellationToken cancellationToken) =>
    Results.Ok(await service.GetBooksAsync(cancellationToken)));

app.MapGet("/api/members", async (
    LibraryService service,
    CancellationToken cancellationToken) =>
    Results.Ok(await service.GetMembersAsync(cancellationToken)));

app.MapGet("/api/loans", async (
    int? memberId,
    LibraryService service,
    CancellationToken cancellationToken) =>
    Results.Ok(await service.GetLoansAsync(memberId, cancellationToken)));

app.MapPost("/api/loans", async (
    HttpRequest httpRequest,
    LibraryService service,
    CancellationToken cancellationToken) =>
{
    var request = await BorrowRequest.ReadAsync(httpRequest, cancellationToken);
    return Results.Json(
        await service.BorrowAsync(request.MemberId, request.BookId, cancellationToken),
        statusCode: StatusCodes.Status201Created);
});

app.MapPost("/api/loans/{loanId:int}/return", async (
    int loanId,
    LibraryService service,
    CancellationToken cancellationToken) =>
    Results.Ok(await service.ReturnAsync(loanId, cancellationToken)));

app.MapPost("/api/members/{memberId:int}/pay-fines", async (
    int memberId,
    LibraryService service,
    CancellationToken cancellationToken) =>
    Results.Ok(await service.PayFinesAsync(memberId, cancellationToken)));

app.Run();

public sealed class BorrowRequest
{
    private static readonly JsonSerializerOptions SerializerOptions =
        new(JsonSerializerDefaults.Web);

    public int MemberId { get; set; }

    public int BookId { get; set; }

    public static async Task<BorrowRequest> ReadAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        BorrowRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<BorrowRequest>(
                request.Body,
                SerializerOptions,
                cancellationToken);
        }
        catch (JsonException)
        {
            throw LibraryException.Rule("Invalid request body.");
        }

        return body ?? throw LibraryException.Rule("Invalid request body.");
    }
}

public partial class Program;
