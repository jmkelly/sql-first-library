namespace TheStacks.EventSourcing.Domain;

public sealed record LibrarySettings(
    int LoanPeriodDays,
    int MaxActiveLoans,
    decimal DailyFineRate)
{
    public static LibrarySettings Default { get; } = new(14, 3, 0.50m);
}
