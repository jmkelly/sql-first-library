using TheStacks.Clean.Application.UseCases;
using TheStacks.Clean.Domain;
using TheStacks.Clean.Infrastructure;
using TheStacks.Clean.Infrastructure.Database;
using TheStacks.Clean.Web.Contracts;
using TheStacks.Clean.Web.Middleware;

var builder = WebApplication.CreateBuilder(args);

// The shared UI expects PascalCase success payloads. Metadata and error
// bodies use lower-case anonymous properties, which null leaves untouched.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = null;
});

builder.Services.AddCleanInfrastructure();

builder.Services.AddSingleton(LibraryPolicy.Default);
builder.Services.AddScoped<GetBooks>();
builder.Services.AddScoped<GetMembers>();
builder.Services.AddScoped<GetLoans>();
builder.Services.AddScoped<BorrowBook>();
builder.Services.AddScoped<ReturnBook>();
builder.Services.AddScoped<PayFines>();

var app = builder.Build();

// Create the SQLite schema and apply the idempotent seed before serving.
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync();
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.MapGet("/", () => Results.Ok(new
{
    pattern = "clean",
    hub = "http://localhost:5080/?pattern=clean"
}));

app.MapGet("/api/meta", () => Results.Ok(new
{
    slug = "clean",
    name = "Clean / hexagonal",
    family = "Ports and adapters",
    port = 5086,
    tagline = "The domain at the centre.",
    database = SqliteDatabase.DatabaseName,
    source = "patterns/clean"
}));

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    database = SqliteDatabase.DatabaseName,
    pattern = "clean"
}));

app.MapGet("/api/books", async (GetBooks useCase, CancellationToken ct) =>
    Results.Ok(await useCase.ExecuteAsync(ct)));

app.MapGet("/api/members", async (GetMembers useCase, CancellationToken ct) =>
    Results.Ok(await useCase.ExecuteAsync(ct)));

app.MapGet("/api/loans", async (int? memberId, GetLoans useCase, CancellationToken ct) =>
    Results.Ok(await useCase.ExecuteAsync(memberId, ct)));

app.MapPost("/api/loans", async (
    BorrowBookRequest request,
    BorrowBook useCase,
    CancellationToken ct) =>
{
    var result = await useCase.ExecuteAsync(request.MemberId, request.BookId, ct);
    return Results.Json(result, statusCode: StatusCodes.Status201Created);
});

app.MapPost("/api/loans/{loanId:int}/return", async (
    int loanId,
    ReturnBook useCase,
    CancellationToken ct) =>
    Results.Ok(await useCase.ExecuteAsync(loanId, ct)));

app.MapPost("/api/members/{memberId:int}/pay-fines", async (
    int memberId,
    PayFines useCase,
    CancellationToken ct) =>
    Results.Ok(await useCase.ExecuteAsync(memberId, ct)));

app.Run();

public partial class Program;
