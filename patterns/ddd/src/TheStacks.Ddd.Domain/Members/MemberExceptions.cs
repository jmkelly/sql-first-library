using TheStacks.Ddd.Domain.Common;

namespace TheStacks.Ddd.Domain.Members;

public sealed class InactiveMemberException() : DomainException("Member is inactive.")
{
    public override DomainErrorKind Kind => DomainErrorKind.RuleViolation;
}

public sealed class MemberNotFoundException() : DomainException("Member not found.")
{
    public override DomainErrorKind Kind => DomainErrorKind.NotFound;
}
