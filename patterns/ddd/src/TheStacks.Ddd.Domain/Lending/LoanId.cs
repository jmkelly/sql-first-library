namespace TheStacks.Ddd.Domain.Lending;

public readonly record struct LoanId(int Value)
{
    public static LoanId None => new(0);

    public override string ToString() => Value.ToString();
}
