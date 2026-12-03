namespace TheStacks.Cqrs.Tests;

[Collection("cqrs-database")]
public sealed class DatabaseTests(CqrsFixture fixture)
{
    [Fact]
    public async Task ActiveLoanIndex_IsUniqueAndPartial()
    {
        var definition = await fixture.ScalarStringAsync(
            "SELECT sql FROM sqlite_master WHERE type = 'index' AND name = 'UX_Loans_ActiveBook';");

        Assert.Contains("UNIQUE INDEX", definition);
        Assert.Contains("WHERE ReturnedAt IS NULL", definition);
    }

    [Fact]
    public async Task LibrarySettings_AreTheDocumentedPolicy()
    {
        var row = await fixture.ScalarStringAsync(
            "SELECT LoanPeriodDays || ',' || MaxActiveLoans || ',' || DailyFineRate FROM LibrarySettings WHERE SettingId = 1;");

        Assert.Equal("14,3,0.5", row);
    }
}
