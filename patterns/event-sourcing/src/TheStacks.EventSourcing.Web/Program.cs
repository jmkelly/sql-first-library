using System.Text.Json;
using TheStacks.EventSourcing.Domain;
using TheStacks.EventSourcing.Infrastructure.Application;
using TheStacks.EventSourcing.Infrastructure.Database;
using TheStacks.EventSourcing.Infrastructure.Events;
using TheStacks.EventSourcing.Infrastructure.Projections;
using TheStacks.EventSourcing.Infrastructure.Seeding;

var builder = WebApplication.CreateBuilder(args);

// Success payloads are PascalCase by contract. The metadata and error payloads
// are anonymous objects with the exact lowercase names the contract lists.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = null;
    options.SerializerOptions.DictionaryKeyPolicy = null;
});

builder.Services.AddSingleton<DatabaseConnection>();
builder.Services.AddSingleton<DatabaseHost>();
builder.Services.AddSingleton<DatabaseInitializer>();
builder.Services.AddSingleton<EventStore>();
builder.Services.AddSingleton<EventProjector>();
builder.Services.AddSingleton<ProjectionRebuilder>();
builder.Services.AddSingleton<SeedService>();
builder.Services.AddSingleton<LibraryQueries>();
builder.Services.AddSingleton<LibraryService>();
builder.Services.AddSingleton(LibrarySettings.Default);
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);

var app = builder.Build();

// Resolve the SQLite database file, create the schema, ensure seed streams, rebuild projections.
await app.Services.GetRequiredService<DatabaseInitializer>().InitializeAsync();

app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (LibraryException exception)
    {
        if (context.Response.HasStarted)
        {
            throw;
        }

        context.Response.Clear();
        context.Response.StatusCode = exception.Kind == LibraryErrorKind.NotFound
            ? StatusCodes.Status404NotFound
            : StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(
            new { error = exception.Message },
            context.RequestAborted);
    }
    catch (BadHttpRequestException)
    {
        if (context.Response.HasStarted)
        {
            throw;
        }

        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(
            new { error = "Invalid request body." },
            context.RequestAborted);
    }
    catch (JsonException)
    {
        if (context.Response.HasStarted)
        {
            throw;
        }

        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(
            new { error = "Invalid request body." },
            context.RequestAborted);
    }
    catch (Exception exception)
    {
        if (context.Response.HasStarted)
        {
            throw;
        }

        app.Logger.LogError(exception, "Unhandled exception while processing {Path}.", context.Request.Path);
        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(
            new { error = "An unexpected error occurred." },
            context.RequestAborted);
    }
});

app.MapGet("/", () => Results.Ok(new
{
    pattern = "event-sourcing",
    hub = "http://localhost:5080/?pattern=event-sourcing"
}));

app.MapGet("/api/meta", () => Results.Ok(new
{
    slug = "event-sourcing",
    name = "Event sourcing",
    family = "Event log",
    port = 5089,
    tagline = "The ledger is the source.",
    database = DatabaseBootstrapper.DatabaseName,
    source = "patterns/event-sourcing"
}));

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    database = DatabaseBootstrapper.DatabaseName,
    pattern = "event-sourcing"
}));

app.MapGet("/api/books", async (LibraryQueries queries, CancellationToken cancellationToken) =>
    Results.Ok(await queries.GetBooksAsync(cancellationToken)));

app.MapGet("/api/members", async (LibraryQueries queries, CancellationToken cancellationToken) =>
    Results.Ok(await queries.GetMembersAsync(cancellationToken)));

app.MapGet("/api/loans", async (
    int? memberId,
    LibraryQueries queries,
    CancellationToken cancellationToken) =>
    Results.Ok(await queries.GetLoansAsync(memberId, cancellationToken)));

app.MapPost("/api/loans", async (
    BorrowLoanRequest request,
    LibraryService lending,
    CancellationToken cancellationToken) =>
{
    var result = await lending.BorrowAsync(request.MemberId, request.BookId, cancellationToken);
    return Results.Json(result, statusCode: StatusCodes.Status201Created);
});

app.MapPost("/api/loans/{loanId:int}/return", async (
    int loanId,
    LibraryService lending,
    CancellationToken cancellationToken) =>
    Results.Ok(await lending.ReturnAsync(loanId, cancellationToken)));

app.MapPost("/api/members/{memberId:int}/pay-fines", async (
    int memberId,
    LibraryService lending,
    CancellationToken cancellationToken) =>
    Results.Ok(await lending.PayFinesAsync(memberId, cancellationToken)));

app.Run();

public sealed record BorrowLoanRequest(int MemberId, int BookId);

public partial class Program;
