namespace TheStacks.Ddd.Domain.Members;

public readonly record struct MemberId(int Value)
{
    public static MemberId None => new(0);

    public override string ToString() => Value.ToString();
}
