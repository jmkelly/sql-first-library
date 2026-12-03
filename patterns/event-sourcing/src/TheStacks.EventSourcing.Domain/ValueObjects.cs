namespace TheStacks.EventSourcing.Domain;

public readonly record struct LoanId
{
    public LoanId(int value)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "A loan id must be positive.");
        }

        Value = value;
    }

    public int Value { get; }

    public override string ToString() => Value.ToString();
}

public readonly record struct MemberId
{
    public MemberId(int value)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "A member id must be positive.");
        }

        Value = value;
    }

    public int Value { get; }

    public override string ToString() => Value.ToString();
}

public readonly record struct BookId
{
    public BookId(int value)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "A book id must be positive.");
        }

        Value = value;
    }

    public int Value { get; }

    public override string ToString() => Value.ToString();
}

public readonly record struct Money
{
    public Money(decimal amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Money cannot be negative.");
        }

        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
    }

    public decimal Amount { get; }

    public static Money Zero => new(0m);

    public static Money AssessFine(int daysLate, decimal dailyFineRate)
    {
        if (daysLate < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(daysLate), "Days late cannot be negative.");
        }

        if (dailyFineRate < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dailyFineRate), "The daily fine rate cannot be negative.");
        }

        return new Money(daysLate * dailyFineRate);
    }
}
