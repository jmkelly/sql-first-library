using Microsoft.EntityFrameworkCore;
using TheStacks.Ddd.Domain.Catalog;
using TheStacks.Ddd.Domain.Common;
using TheStacks.Ddd.Domain.Lending;
using TheStacks.Ddd.Domain.Members;
using TheStacks.Ddd.Domain.ReadModels;
using TheStacks.Ddd.Domain.Repositories;
using TheStacks.Ddd.Infrastructure;
using TheStacks.Ddd.Infrastructure.Bootstrap;
using TheStacks.Ddd.Infrastructure.DomainEvents;
using TheStacks.Ddd.Infrastructure.Persistence;
using TheStacks.Ddd.Infrastructure.Queries;
using TheStacks.Ddd.Infrastructure.Repositories;
using TheStacks.Ddd.Web;
using TheStacks.Ddd.Web.Application;
using TheStacks.Ddd.Web.Contracts;

var builder = WebApplication.CreateBuilder(args);

// The shared UI reads PascalCase properties. Do not let ASP.NET's camelCase
// defaults rename them.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = null;
    options.SerializerOptions.DictionaryKeyPolicy = null;
});

builder.Services.AddSingleton<DatabaseHost>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddScoped<StacksDddDbContext>(services =>
{
    var database = services.GetRequiredService<DatabaseHost>();
    var options = new DbContextOptionsBuilder<StacksDddDbContext>()
        .UseSqlite(database.ConnectionString)
        .Options;

    return new StacksDddDbContext(options);
});

builder.Services.AddScoped<IMemberRepository, MemberRepository>();
builder.Services.AddScoped<IBookRepository, BookRepository>();
builder.Services.AddScoped<ILoanRepository, LoanRepository>();
builder.Services.AddScoped<ILibraryQueries, LibraryQueries>();
builder.Services.AddScoped<IUnitOfWork, LibraryUnitOfWork>();
builder.Services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
builder.Services.AddScoped<IDomainEventHandler, LoggingDomainEventHandler>();

builder.Services.AddScoped<BorrowBookHandler>();
builder.Services.AddScoped<ReturnBookHandler>();
builder.Services.AddScoped<PayFinesHandler>();

var app = builder.Build();

var database = app.Services.GetRequiredService<DatabaseHost>();
await database.StartAsync();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<StacksDddDbContext>();
    await db.Database.EnsureCreatedAsync();
    await LibrarySeeder.SeedAsync(db);
}

app.UseMiddleware<ErrorHandlingMiddleware>();

app.MapGet("/", () => Results.Ok(new
{
    pattern = "ddd",
    hub = "http://localhost:5080/?pattern=ddd"
}));

app.MapGet("/api/meta", () => Results.Ok(new
{
    slug = "ddd",
    name = "Tactical DDD",
    family = "Rich domain",
    port = 5087,
    tagline = "A library that guards its invariants.",
    database = DatabaseHost.DatabaseName,
    source = "patterns/ddd"
}));

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    database = DatabaseHost.DatabaseName,
    pattern = "ddd"
}));

app.MapGet("/api/books", async (ILibraryQueries queries, CancellationToken cancellationToken) =>
    Results.Ok(await queries.GetBooksAsync(cancellationToken)));

app.MapGet("/api/members", async (ILibraryQueries queries, CancellationToken cancellationToken) =>
    Results.Ok(await queries.GetMembersAsync(cancellationToken)));

app.MapGet("/api/loans", async (
    int? memberId,
    ILibraryQueries queries,
    CancellationToken cancellationToken) =>
{
    var filter = memberId is null ? (MemberId?)null : new MemberId(memberId.Value);
    return Results.Ok(await queries.GetLoansAsync(filter, cancellationToken));
});

app.MapPost("/api/loans", async (
    BorrowRequest request,
    BorrowBookHandler handler,
    CancellationToken cancellationToken) =>
{
    var receipt = await handler.HandleAsync(
        new MemberId(request.MemberId),
        new BookId(request.BookId),
        cancellationToken);

    return Results.Created($"/api/loans/{receipt.LoanId}", receipt);
});

app.MapPost("/api/loans/{loanId:int}/return", async (
    int loanId,
    ReturnBookHandler handler,
    CancellationToken cancellationToken) =>
{
    var receipt = await handler.HandleAsync(new LoanId(loanId), cancellationToken);
    return Results.Ok(receipt);
});

app.MapPost("/api/members/{memberId:int}/pay-fines", async (
    int memberId,
    PayFinesHandler handler,
    CancellationToken cancellationToken) =>
{
    var receipt = await handler.HandleAsync(new MemberId(memberId), cancellationToken);
    return Results.Ok(receipt);
});

app.Run();

public partial class Program;
