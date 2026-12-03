using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheStacks.Clean.Application.Abstractions;
using TheStacks.Clean.Application.Abstractions.Persistence;
using TheStacks.Clean.Infrastructure.Database;
using TheStacks.Clean.Infrastructure.Persistence;
using TheStacks.Clean.Infrastructure.Time;

namespace TheStacks.Clean.Infrastructure;

/// <summary>
/// The adapter composition: EF Core SQLite behind the application ports.
/// Web only has to call this and register the use cases.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddCleanInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<SqliteDatabase>();

        services.AddDbContext<LibraryDbContext>((provider, options) =>
        {
            var database = provider.GetRequiredService<SqliteDatabase>();
            options.UseSqlite(database.ConnectionString);
        });

        services.AddScoped<IBookRepository, EfBookRepository>();
        services.AddScoped<IMemberRepository, EfMemberRepository>();
        services.AddScoped<ILoanRepository, EfLoanRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<DatabaseInitializer>();

        services.AddSingleton<IClock, SystemClock>();

        return services;
    }
}
