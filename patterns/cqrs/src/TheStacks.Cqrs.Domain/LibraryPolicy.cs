namespace TheStacks.Cqrs.Domain;

/// <summary>
/// The lending policy. It is persisted in the write model so the command handlers
/// never hard-code the loan period, limit or fine rate.
/// </summary>
public sealed class LibraryPolicy
{
    private LibraryPolicy()
    {
    }

    public LibraryPolicy(int loanPeriodDays, int maxActiveLoans, decimal dailyFineRate)
    {
        if (loanPeriodDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(loanPeriodDays));
        }

        if (maxActiveLoans <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxActiveLoans));
        }

        if (dailyFineRate < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dailyFineRate));
        }

        SettingId = 1;
        LoanPeriodDays = loanPeriodDays;
        MaxActiveLoans = maxActiveLoans;
        DailyFineRate = dailyFineRate;
    }

    public int SettingId { get; private set; }

    public int LoanPeriodDays { get; private set; }

    public int MaxActiveLoans { get; private set; }

    public decimal DailyFineRate { get; private set; }

    public static LibraryPolicy Default => new(14, 3, 0.50m);
}
