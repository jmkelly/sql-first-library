using Microsoft.Extensions.DependencyInjection;
using TheStacks.ModularMonolith.Catalog;
using TheStacks.ModularMonolith.Lending;
using TheStacks.ModularMonolith.Membership;

namespace TheStacks.ModularMonolith.Tests;

[Collection("api")]
public sealed class ModuleBoundaryTests : ApiTestBase
{
    public ModuleBoundaryTests(ModularMonolithFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task GetMembers_ComposesMembershipMembers_WithLendingSummaries()
    {
        var memberId = await Fixture.CreateMemberAsync();
        var firstBookId = await Fixture.CreateBookAsync();
        var secondBookId = await Fixture.CreateBookAsync();

        var borrowed = await BorrowAsync(memberId, firstBookId);
        var loanId = borrowed.GetProperty("LoanId").GetInt32();

        var whileBorrowing = await GetMemberAsync(memberId);
        Assert.Equal(1, whileBorrowing.GetProperty("ActiveLoans").GetInt32());
        Assert.Equal(0m, whileBorrowing.GetProperty("OutstandingFines").GetDecimal());

        await Fixture.MoveLoanIntoPastAsync(loanId, daysLate: 2);

        using (var returned = await PostReturnAsync(loanId))
        {
            Assert.Equal(System.Net.HttpStatusCode.OK, returned.StatusCode);
        }

        var afterFine = await GetMemberAsync(memberId);
        Assert.Equal(0, afterFine.GetProperty("ActiveLoans").GetInt32());
        Assert.Equal(1.00m, afterFine.GetProperty("OutstandingFines").GetDecimal());
        Assert.StartsWith("Test Member ", afterFine.GetProperty("FullName").GetString());
        Assert.EndsWith("@test.local", afterFine.GetProperty("Email").GetString());

        // The summary changes again when lending state changes, proving the
        // response is not built from a single module's tables.
        using (var paid = await PostPayFinesAsync(memberId))
        {
            Assert.Equal(System.Net.HttpStatusCode.OK, paid.StatusCode);
        }

        await BorrowAsync(memberId, secondBookId);

        var afterSecondBorrow = await GetMemberAsync(memberId);
        Assert.Equal(1, afterSecondBorrow.GetProperty("ActiveLoans").GetInt32());
        Assert.Equal(0m, afterSecondBorrow.GetProperty("OutstandingFines").GetDecimal());
    }

    [Fact]
    public async Task ModuleTables_UsePrefixes_AndHaveNoForeignKeysAcrossModules()
    {
        var tables = await Fixture.GetTablesAsync();

        Assert.Contains("CatalogBooks", tables);
        Assert.Contains("MembershipMembers", tables);
        Assert.Contains("LendingLoans", tables);
        Assert.Contains("LendingLibrarySettings", tables);

        Assert.All(
            tables,
            table => Assert.True(
                table.StartsWith("Catalog", StringComparison.Ordinal) ||
                table.StartsWith("Membership", StringComparison.Ordinal) ||
                table.StartsWith("Lending", StringComparison.Ordinal),
                $"Table {table} is not owned by a module prefix."));

        Assert.Equal(0, await Fixture.CountTablesWithForeignKeysAsync());
        Assert.Equal(1, await Fixture.CountActiveLoanIndexesAsync());
    }

    [Fact]
    public async Task ModuleContracts_AreResolvable_AndPersistenceStaysInternal()
    {
        using var scope = Fixture.Factory.Services.CreateScope();

        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogModule>();
        var membership = scope.ServiceProvider.GetRequiredService<IMembershipModule>();
        var lending = scope.ServiceProvider.GetRequiredService<ILendingModule>();

        Assert.True((await catalog.GetBooksAsync()).Count >= 8);
        Assert.True((await membership.GetMembersAsync()).Count >= 3);
        Assert.NotNull(await lending.GetLoansAsync());

        var moduleAssemblies = new[]
        {
            typeof(ICatalogModule).Assembly,
            typeof(IMembershipModule).Assembly,
            typeof(ILendingModule).Assembly
        };

        foreach (var assembly in moduleAssemblies)
        {
            var contextTypes = assembly
                .GetTypes()
                .Where(type => type.Name.EndsWith("DbContext", StringComparison.Ordinal))
                .ToArray();

            var contextType = Assert.Single(contextTypes);
            Assert.False(
                contextType.IsPublic,
                $"{contextType.Name} must stay inside its module.");
        }
    }
}
