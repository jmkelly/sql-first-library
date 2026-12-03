namespace TheStacks.Layered.Domain.Entities;

/// <summary>
/// The single row of lending settings (14 days, 3 active loans, $0.50/day).
/// </summary>
public sealed class LibrarySettings
{
    public int SettingId { get; set; }

    public int LoanPeriodDays { get; set; }

    public int MaxActiveLoans { get; set; }

    public decimal DailyFineRate { get; set; }
}
