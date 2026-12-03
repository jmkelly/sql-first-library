namespace TheStacks.ModularMonolith.Lending;

/// <summary>Lending-owned policy row, seeded once per database.</summary>
internal sealed class LibrarySettings
{
    public int SettingId { get; set; } = 1;

    public int LoanPeriodDays { get; set; } = 14;

    public int MaxActiveLoans { get; set; } = 3;

    public decimal DailyFineRate { get; set; } = 0.50m;
}
