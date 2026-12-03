namespace TheStacks.Clean.Domain;

/// <summary>
/// The lending policy is a value object: two policies with the same numbers are
/// interchangeable. The infrastructure does not own these values; the
/// application composes the policy and hands it to the use cases.
/// </summary>
public sealed record LibraryPolicy(int LoanPeriodDays, int MaxActiveLoans, decimal DailyFineRate)
{
    public static LibraryPolicy Default { get; } = new(14, 3, 0.50m);
}
