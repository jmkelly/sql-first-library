using TheStacks.VerticalSlice.Web.Features.Catalogue;
using TheStacks.VerticalSlice.Web.Features.Loans;
using TheStacks.VerticalSlice.Web.Features.Members;
using TheStacks.VerticalSlice.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    // The shared UI reads PascalCase property names.
    options.SerializerOptions.PropertyNamingPolicy = null;
});

// Let the error middleware shape malformed-body failures into the contract response.
builder.Services.Configure<RouteHandlerOptions>(options =>
{
    options.ThrowOnBadRequest = true;
});

builder.Services.AddSingleton<DatabaseHost>();
builder.Services.AddSingleton<SqliteConnectionFactory>();

var app = builder.Build();

// Create the SQLite file and seed it once; never delete it on startup.
await app.Services.GetRequiredService<DatabaseHost>().StartAsync();

app.UseMiddleware<ApiExceptionMiddleware>();

app.MapGet("/", () => Results.Ok(new
{
    pattern = "vertical-slice",
    hub = "http://localhost:5080/?pattern=vertical-slice"
}));

app.MapGet("/api/meta", () => Results.Ok(new
{
    slug = "vertical-slice",
    name = "Vertical slice",
    family = "Feature folders",
    port = 5085,
    tagline = "One request, one slice.",
    database = DatabaseBootstrapper.DatabaseName,
    source = "patterns/vertical-slice"
}));

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    database = DatabaseBootstrapper.DatabaseName,
    pattern = "vertical-slice"
}));

app.MapGetBooks();
app.MapGetMembers();
app.MapGetLoans();
app.MapBorrowBook();
app.MapReturnBook();
app.MapPayFines();

app.Run();

public partial class Program;
