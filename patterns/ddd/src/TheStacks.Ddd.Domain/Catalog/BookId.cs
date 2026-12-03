namespace TheStacks.Ddd.Domain.Catalog;

public readonly record struct BookId(int Value)
{
    public static BookId None => new(0);

    public override string ToString() => Value.ToString();
}
