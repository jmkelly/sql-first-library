using Dapper;
using Microsoft.AspNetCore.Routing;
using TheStacks.Dapper.Web.Contracts;
using TheStacks.Dapper.Web.Data;
using TheStacks.Dapper.Web.Domain;
using TheStacks.Dapper.Web.Serialization;

var builder = WebApplication.CreateBuilder(args);

// SQLite returns integers for zero money values and REAL for positive ones.
// Register once, before the first query, so Dapper reads both as decimal.
SqlMapper.AddTypeHandler(new SqliteDecimalTypeHandler());

// Make malformed JSON throw BadHttpRequestException in every environment, so
// the middleware below can return the contract's { "error": ... } body.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

// The shared UI reads PascalCase properties (BookId, Title, ...). Property
// naming is disabled globally; error bodies still use their own lowercase
// "error" property below.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = null;
    options.SerializerOptions.Converters.Add(new UtcDateTimeJsonConverter());
});

builder.Services.AddSingleton<DatabaseHost>();
builder.Services.AddSingleton<LibraryRepository>();
builder.Services.AddSingleton<LendingService>();

var app = builder.Build();

// Create/seed StacksDapper before serving requests. The database is never dropped.
var database = app.Services.GetRequiredService<DatabaseHost>();
await database.StartAsync();

// One JSON error shape for rule violations, malformed bodies and surprises.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (LibraryException ex)
    {
        if (context.Response.HasStarted)
        {
            throw;
        }

        context.Response.Clear();
        context.Response.StatusCode = ex.StatusCode;
        await context.Response.WriteAsJsonAsync(new { error = ex.Message });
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

        app.Logger.LogError(ex, "Unhandled exception while processing {Path}.", context.Request.Path);
        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new { error = "An unexpected error occurred." });
    }
});

app.MapGet("/", () => Results.Ok(new
{
    pattern = "dapper",
    hub = "http://localhost:5080/?pattern=dapper"
}));

app.MapGet("/api/meta", () => Results.Ok(new
{
    slug = "dapper",
    name = "Dapper",
    family = "Micro-ORM",
    port = 5082,
    tagline = "Hand-written SQL, mapped in C#.",
    database = DatabaseBootstrapper.DatabaseName,
    source = "patterns/dapper"
}));

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    database = DatabaseBootstrapper.DatabaseName,
    pattern = "dapper"
}));

app.MapGet("/api/books", async (LendingService service, CancellationToken ct) =>
    Results.Ok(await service.GetBooksAsync(ct)));

app.MapGet("/api/members", async (LendingService service, CancellationToken ct) =>
    Results.Ok(await service.GetMembersAsync(ct)));

app.MapGet("/api/loans", async (int? memberId, LendingService service, CancellationToken ct) =>
    Results.Ok(await service.GetLoansAsync(memberId, ct)));

app.MapPost("/api/loans", async (
    BorrowRequest request,
    LendingService service,
    CancellationToken ct) =>
{
    var loan = await service.BorrowAsync(request, ct);
    return Results.Created($"/api/loans/{loan.LoanId}", loan);
});

app.MapPost("/api/loans/{loanId:int}/return", async (
    int loanId,
    LendingService service,
    CancellationToken ct) =>
    Results.Ok(await service.ReturnAsync(loanId, ct)));

app.MapPost("/api/members/{memberId:int}/pay-fines", async (
    int memberId,
    LendingService service,
    CancellationToken ct) =>
    Results.Ok(await service.PayFinesAsync(memberId, ct)));

app.Run();

public partial class Program;
