using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheStacks.Cqrs.Application.Abstractions;
using TheStacks.Cqrs.Infrastructure.Bootstrap;
using TheStacks.Cqrs.Infrastructure.Persistence;
using TheStacks.Cqrs.Infrastructure.ReadModel;

namespace TheStacks.Cqrs.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddCqrsInfrastructure(this IServiceCollection services)
    {
        services.AddDbContext<LibraryWriteDbContext>((provider, options) =>
            options.UseSqlite(provider.GetRequiredService<DatabaseHost>().ConnectionString));

        services.AddScoped<IMemberRepository, MemberRepository>();
        services.AddScoped<IBookRepository, BookRepository>();
        services.AddScoped<ILoanRepository, LoanRepository>();
        services.AddScoped<ILibraryPolicyRepository, LibraryPolicyRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<ILibraryReadModel, DapperLibraryReadModel>();

        return services;
    }
}
