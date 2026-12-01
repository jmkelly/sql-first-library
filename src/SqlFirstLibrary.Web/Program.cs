using SqlFirstLibrary.Web.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<DatabaseHost>();
builder.Services.AddProblemDetails();

var app = builder.Build();

// Start SQL Server (test container by default) and apply the inlined schema.
var database = app.Services.GetRequiredService<DatabaseHost>();
await database.StartAsync();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    database = DatabaseBootstrapper.DatabaseName
}));

// TODO(implementation): register LibraryRepository, map /api/books, /api/members,
// /api/loans, /api/loans/{id}/return, /api/members/{id}/pay-fines, and map
// SqlException 50001 -> 400, 50002 -> 404 with a JSON { "error": "..." } body.

app.Run();

public partial class Program;
