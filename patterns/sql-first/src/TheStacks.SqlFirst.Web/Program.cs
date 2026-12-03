using Microsoft.Data.SqlClient;
using TheStacks.SqlFirst.Web.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<DatabaseHost>();
builder.Services.AddSingleton<LibraryRepository>();
builder.Services.AddProblemDetails();

var app = builder.Build();

// Start SQL Server (test container by default) and apply the inlined schema.
var database = app.Services.GetRequiredService<DatabaseHost>();
await database.StartAsync();

// Keep SQL business-rule errors and unexpected failures in one JSON shape.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (SqlException ex) when (ex.Number is 50001 or 50002)
    {
        if (context.Response.HasStarted)
        {
            throw;
        }

        context.Response.Clear();
        context.Response.StatusCode = ex.Number == 50002
            ? StatusCodes.Status404NotFound
            : StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
    catch (BadHttpRequestException ex)
    {
        if (context.Response.HasStarted)
        {
            throw;
        }

        context.Response.Clear();
        context.Response.StatusCode = ex.StatusCode;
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
    pattern = "sql-first",
    hub = "http://localhost:5080/?pattern=sql-first"
}));

app.MapGet("/api/meta", () => Results.Ok(new
{
    slug = "sql-first",
    name = "SQL-first",
    family = "Fat database",
    port = 5081,
    tagline = "The rules live in T-SQL.",
    database = DatabaseBootstrapper.DatabaseName,
    source = "patterns/sql-first"
}));

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    database = DatabaseBootstrapper.DatabaseName,
    pattern = "sql-first"
}));

app.MapGet("/api/books", async (LibraryRepository repository, CancellationToken ct) =>
    Results.Text(await repository.GetBooksAsync(ct), "application/json"));

app.MapGet("/api/members", async (LibraryRepository repository, CancellationToken ct) =>
    Results.Text(await repository.GetMembersAsync(ct), "application/json"));

app.MapGet("/api/loans", async (int? memberId, LibraryRepository repository, CancellationToken ct) =>
    Results.Text(await repository.GetLoansAsync(memberId, ct), "application/json"));

app.MapPost("/api/loans", async (
    BorrowLoanRequest request,
    LibraryRepository repository,
    CancellationToken ct) =>
    Results.Text(
        await repository.BorrowBookAsync(request.MemberId, request.BookId, ct),
        "application/json",
        statusCode: StatusCodes.Status201Created));

app.MapPost("/api/loans/{loanId:int}/return", async (
    int loanId,
    LibraryRepository repository,
    CancellationToken ct) =>
    Results.Text(
        await repository.ReturnBookAsync(loanId, ct),
        "application/json"));

app.MapPost("/api/members/{memberId:int}/pay-fines", async (
    int memberId,
    LibraryRepository repository,
    CancellationToken ct) =>
    Results.Text(
        await repository.PayMemberFinesAsync(memberId, ct),
        "application/json"));

app.Run();

public record BorrowLoanRequest(int MemberId, int BookId);

public partial class Program;
