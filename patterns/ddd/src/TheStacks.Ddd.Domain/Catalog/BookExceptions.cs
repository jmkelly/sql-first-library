using TheStacks.Ddd.Domain.Common;

namespace TheStacks.Ddd.Domain.Catalog;

public sealed class BookAlreadyOnLoanException() : DomainException("Book is already on loan.")
{
    public override DomainErrorKind Kind => DomainErrorKind.RuleViolation;
}

public sealed class BookNotFoundException() : DomainException("Book not found.")
{
    public override DomainErrorKind Kind => DomainErrorKind.NotFound;
}
