namespace TheStacks.EfCore.Web.Models;

public sealed class LibrarySetting
{
    public byte SettingId { get; set; }

    public int LoanPeriodDays { get; set; }

    public int MaxActiveLoans { get; set; }

    public decimal DailyFineRate { get; set; }
}
