using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheStacks.Layered.Application.Abstractions;
using TheStacks.Layered.Infrastructure.Persistence;
using TheStacks.Layered.Infrastructure.Repositories;

namespace TheStacks.Layered.Infrastructure;

/// <summary>
/// Composition for the infrastructure layer. The web project calls this once;
/// repositories and the EF Core implementation never leak into controllers.
/// </summary>
public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddLayeredInfrastructure(
        this IServiceCollection services,
        string? configuredConnectionString)
    {
        var connectionString = string.IsNullOrWhiteSpace(configuredConnectionString)
            ? SqliteDatabase.DefaultConnectionString
            : configuredConnectionString;

        var database = new SqliteDatabase(connectionString);
        services.AddSingleton(database);

        services.AddDbContext<LibraryDbContext>(options =>
            options.UseSqlite(database.ConnectionString));

        services.AddScoped<IBookRepository, EfBookRepository>();
        services.AddScoped<IMemberRepository, EfMemberRepository>();
        services.AddScoped<ILoanRepository, EfLoanRepository>();
        services.AddScoped<ILibrarySettingsRepository, EfLibrarySettingsRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        return services;
    }

    public static async Task InitializeLayeredDatabaseAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<SqliteDatabase>();

        DatabaseBootstrapper.EnsureDataDirectory(database.ConnectionString);

        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        await DatabaseBootstrapper.InitializeAsync(db, cancellationToken);
    }
}
