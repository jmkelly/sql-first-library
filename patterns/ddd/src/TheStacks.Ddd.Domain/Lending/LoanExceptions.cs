using TheStacks.Ddd.Domain.Common;

namespace TheStacks.Ddd.Domain.Lending;

public readonly record struct LoanReturn(int DaysLate, Money Fine, DateTime ReturnedAt);

public sealed class ActiveLoanLimitException() : DomainException("Member has reached the active loan limit.")
{
    public override DomainErrorKind Kind => DomainErrorKind.RuleViolation;
}

public sealed class UnpaidFinesException() : DomainException("Member has unpaid fines.")
{
    public override DomainErrorKind Kind => DomainErrorKind.RuleViolation;
}

public sealed class LoanAlreadyReturnedException() : DomainException("Loan has already been returned.")
{
    public override DomainErrorKind Kind => DomainErrorKind.RuleViolation;
}

public sealed class LoanNotFoundException() : DomainException("Loan not found.")
{
    public override DomainErrorKind Kind => DomainErrorKind.NotFound;
}
