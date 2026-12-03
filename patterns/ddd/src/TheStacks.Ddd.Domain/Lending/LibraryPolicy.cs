namespace TheStacks.Ddd.Domain.Lending;

/// <summary>
/// The lending policy is a value object shared by the aggregates that guard the
/// demo's invariants. The defaults are the numbers fixed by the contract.
/// </summary>
public sealed record LibraryPolicy(int LoanPeriodDays, int MaxActiveLoans, decimal DailyFineRate)
{
    public static LibraryPolicy Default { get; } = new(14, 3, 0.50m);
}
