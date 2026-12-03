using TheStacks.Ddd.Domain.Members;

namespace TheStacks.Ddd.Domain.Lending;

public readonly record struct Money : IComparable<Money>
{
    public Money(decimal amount)
    {
        if (amount < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Money cannot be negative.");
        }

        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
    }

    public decimal Amount { get; }

    public static Money Zero => new(0.00m);

    public bool IsZero => Amount == 0m;

    public bool IsPositive => Amount > 0m;

    public static Money FromDaysLate(int daysLate, decimal dailyFineRate) =>
        new(daysLate <= 0 ? 0m : daysLate * dailyFineRate);

    public static Money operator +(Money left, Money right) => new(left.Amount + right.Amount);

    public int CompareTo(Money other) => Amount.CompareTo(other.Amount);

    public override string ToString() => Amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
}
