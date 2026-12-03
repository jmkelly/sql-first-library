using TheStacks.Cqrs.Application.Abstractions;
using TheStacks.Cqrs.Application.Commands;
using TheStacks.Cqrs.Application.Queries;
using TheStacks.Cqrs.Application.ReadModels;
using TheStacks.Cqrs.Infrastructure;
using TheStacks.Cqrs.Infrastructure.Bootstrap;
using TheStacks.Cqrs.Web;

var builder = WebApplication.CreateBuilder(args);

// The shared UI reads PascalCase success payloads and a lowercase { "error": ... }
// envelope. PropertyNamingPolicy = null keeps both exactly as the DTOs declare.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = null;
});

builder.Services.AddCqrsInfrastructure();

var configuredDatabasePath = builder.Configuration["Database:Path"];
var databasePath = string.IsNullOrWhiteSpace(configuredDatabasePath)
    ? Path.Combine(builder.Environment.ContentRootPath, "data", "StacksCqrs.db")
    : Path.GetFullPath(configuredDatabasePath);

builder.Services.AddSingleton(provider => new DatabaseHost(
    databasePath,
    provider.GetRequiredService<ILogger<DatabaseHost>>()));

// Hand-rolled dispatcher wiring. One handler per command/query, no MediatR.
builder.Services.AddScoped<IDispatcher, Dispatcher>();
builder.Services.AddScoped<ICommandHandler<BorrowBookCommand, BorrowBookResult>, BorrowBookHandler>();
builder.Services.AddScoped<ICommandHandler<ReturnBookCommand, ReturnBookResult>, ReturnBookHandler>();
builder.Services.AddScoped<ICommandHandler<PayFinesCommand, PayFinesResult>, PayFinesHandler>();
builder.Services.AddScoped<IQueryHandler<GetBooksQuery, IReadOnlyList<BookView>>, GetBooksHandler>();
builder.Services.AddScoped<IQueryHandler<GetMembersQuery, IReadOnlyList<MemberView>>, GetMembersHandler>();
builder.Services.AddScoped<IQueryHandler<GetLoansQuery, IReadOnlyList<LoanView>>, GetLoansHandler>();

var app = builder.Build();

// Initialise the SQLite file (or create it), install the read views and seed
// idempotently. The file is never dropped.
var database = app.Services.GetRequiredService<DatabaseHost>();
await database.StartAsync();

app.UseMiddleware<ErrorHandlingMiddleware>();

app.MapGet("/", () => Results.Ok(new
{
    pattern = "cqrs",
    hub = "http://localhost:5080/?pattern=cqrs"
}));

app.MapGet("/api/meta", () => Results.Ok(new
{
    slug = "cqrs",
    name = "CQRS",
    family = "Command / query split",
    port = 5088,
    tagline = "Write the model, read the view.",
    database = database.DatabaseName,
    source = "patterns/cqrs"
}));

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    database = database.DatabaseName,
    pattern = "cqrs"
}));

// Query path: dispatcher -> query handler -> Dapper-backed read views.
app.MapGet("/api/books", async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
    Results.Json(await dispatcher.AskAsync<GetBooksQuery, IReadOnlyList<BookView>>(
        new GetBooksQuery(),
        cancellationToken)));

app.MapGet("/api/members", async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
    Results.Json(await dispatcher.AskAsync<GetMembersQuery, IReadOnlyList<MemberView>>(
        new GetMembersQuery(),
        cancellationToken)));

app.MapGet("/api/loans", async (
    int? memberId,
    IDispatcher dispatcher,
    CancellationToken cancellationToken) =>
    Results.Json(await dispatcher.AskAsync<GetLoansQuery, IReadOnlyList<LoanView>>(
        new GetLoansQuery(memberId),
        cancellationToken)));

// Command path: dispatcher -> handler -> aggregate -> EF Core write model.
app.MapPost("/api/loans", async (
    BorrowBookRequest request,
    IDispatcher dispatcher,
    CancellationToken cancellationToken) =>
{
    var result = await dispatcher.SendAsync<BorrowBookCommand, BorrowBookResult>(
        new BorrowBookCommand(request.MemberId, request.BookId),
        cancellationToken);

    return Results.Json(result, statusCode: StatusCodes.Status201Created);
});

app.MapPost("/api/loans/{loanId:int}/return", async (
    int loanId,
    IDispatcher dispatcher,
    CancellationToken cancellationToken) =>
{
    var result = await dispatcher.SendAsync<ReturnBookCommand, ReturnBookResult>(
        new ReturnBookCommand(loanId),
        cancellationToken);

    return Results.Json(result);
});

app.MapPost("/api/members/{memberId:int}/pay-fines", async (
    int memberId,
    IDispatcher dispatcher,
    CancellationToken cancellationToken) =>
{
    var result = await dispatcher.SendAsync<PayFinesCommand, PayFinesResult>(
        new PayFinesCommand(memberId),
        cancellationToken);

    return Results.Json(result);
});

app.Run();

public sealed record BorrowBookRequest(int MemberId, int BookId);

public partial class Program;
