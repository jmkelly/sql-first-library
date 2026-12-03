using Microsoft.AspNetCore.Mvc;
using TheStacks.Layered.Application.Services;
using TheStacks.Layered.Infrastructure;
using TheStacks.Layered.Infrastructure.Persistence;
using TheStacks.Layered.Web.Middleware;
using TheStacks.Layered.Web.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        // docs/CONTRACT.md requires PascalCase success JSON.
        options.JsonSerializerOptions.PropertyNamingPolicy = null;
        options.JsonSerializerOptions.DictionaryKeyPolicy = null;
    });

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    // Model-binding failures (including malformed JSON) use the contract's
    // error body instead of ASP.NET's default ValidationProblemDetails.
    options.InvalidModelStateResponseFactory = _ =>
        new BadRequestObjectResult(new ErrorResponse("Invalid request body."));
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ILibraryService, LibraryService>();

var configuredConnectionString = builder.Configuration
    .GetConnectionString(DatabaseBootstrapper.DatabaseName);

if (string.IsNullOrWhiteSpace(configuredConnectionString))
{
    configuredConnectionString = Environment.GetEnvironmentVariable("STACKS_CONNECTION_STRING");
}

builder.Services.AddLayeredInfrastructure(configuredConnectionString);

var app = builder.Build();

// Creates the database/schema if missing and seeds it idempotently.
await app.Services.InitializeLayeredDatabaseAsync();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.MapControllers();

app.Run();

public partial class Program;
