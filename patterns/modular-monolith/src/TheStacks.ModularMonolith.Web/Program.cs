using TheStacks.ModularMonolith.Catalog;
using TheStacks.ModularMonolith.Lending;
using TheStacks.ModularMonolith.Membership;
using TheStacks.ModularMonolith.Web;
using TheStacks.ModularMonolith.Web.Composition;
using TheStacks.ModularMonolith.Web.Contracts;

var builder = WebApplication.CreateBuilder(args);

// Success payloads are PascalCase, exactly as the shared UI expects.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = null;
    options.SerializerOptions.PropertyNameCaseInsensitive = true;
});

builder.Services.AddSingleton<DatabaseHost>();

builder.Services.AddCatalogModule(
    provider => provider.GetRequiredService<DatabaseHost>().ConnectionString);
builder.Services.AddMembershipModule(
    provider => provider.GetRequiredService<DatabaseHost>().ConnectionString);
builder.Services.AddLendingModule(
    provider => provider.GetRequiredService<DatabaseHost>().ConnectionString);

builder.Services.AddScoped<LibraryQueries>();

var app = builder.Build();

// Resolve the SQLite file before resolving module contexts.
var database = app.Services.GetRequiredService<DatabaseHost>();
await database.StartAsync();

// Each module creates and seeds only its own prefixed tables.
await app.Services.InitializeCatalogModuleAsync();
await app.Services.InitializeMembershipModuleAsync();
await app.Services.InitializeLendingModuleAsync();

// Keep framework binding failures and unexpected failures in the contract's
// { "error": "..." } shape.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (BadHttpRequestException)
    {
        if (context.Response.HasStarted)
        {
            throw;
        }

        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { error = "Invalid request body." });
    }
    catch (Exception ex)
    {
        if (context.Response.HasStarted)
        {
            throw;
        }

        app.Logger.LogError(
            ex,
            "Unhandled exception while processing {Path}.",
            context.Request.Path);

        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new { error = "An unexpected error occurred." });
    }
});

app.MapGet("/", () => Results.Ok(new
{
    pattern = "modular-monolith",
    hub = "http://localhost:5080/?pattern=modular-monolith"
}));

app.MapGet("/api/meta", (DatabaseHost host) => Results.Ok(new
{
    slug = "modular-monolith",
    name = "Modular monolith",
    family = "Bounded contexts",
    port = 5090,
    tagline = "One process, firm boundaries.",
    database = host.DatabaseName,
    source = "patterns/modular-monolith"
}));

app.MapGet("/api/health", (DatabaseHost host) => Results.Ok(new
{
    status = "ok",
    database = host.DatabaseName,
    pattern = "modular-monolith"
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
    HttpRequest request,
    ILendingModule lending,
    CancellationToken cancellationToken) =>
{
    var body = await RequestJson.ReadAsync<BorrowRequest>(request, cancellationToken);
    if (body is null)
    {
        return ApiResults.InvalidBody();
    }

    var outcome = await lending.BorrowAsync(body.MemberId, body.BookId, cancellationToken);
    if (outcome.Status != BorrowStatus.Borrowed)
    {
        return ApiResults.FromBorrowFailure(outcome.Status);
    }

    return Results.Json(
        new BorrowResponse(outcome.LoanId, body.MemberId, body.BookId, outcome.DueAt),
        statusCode: StatusCodes.Status201Created);
});

app.MapPost("/api/loans/{loanId:int}/return", async (
    int loanId,
    ILendingModule lending,
    CancellationToken cancellationToken) =>
{
    var outcome = await lending.ReturnAsync(loanId, cancellationToken);
    if (outcome.Status != ReturnStatus.Returned)
    {
        return ApiResults.FromReturnFailure(outcome.Status);
    }

    return Results.Ok(new ReturnResponse(
        outcome.LoanId,
        outcome.DaysLate,
        outcome.FineAmount,
        outcome.ReturnedAt));
});

app.MapPost("/api/members/{memberId:int}/pay-fines", async (
    int memberId,
    ILendingModule lending,
    CancellationToken cancellationToken) =>
{
    var outcome = await lending.PayFinesAsync(memberId, cancellationToken);
    if (outcome.Status != PayFinesStatus.Paid)
    {
        return ApiResults.FromPayFinesFailure(outcome.Status);
    }

    return Results.Ok(new PayFinesResponse(outcome.MemberId, outcome.AmountPaid));
});

app.Run();

public partial class Program;
