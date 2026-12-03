using TheStacks.Ddd.Domain.Catalog;
using TheStacks.Ddd.Domain.Common;
using TheStacks.Ddd.Domain.Lending;
using TheStacks.Ddd.Domain.Members;

namespace TheStacks.Ddd.Domain.Events;

public sealed record BookBorrowed(
    MemberId MemberId,
    BookId BookId,
    DateTime BorrowedAt,
    DueDate DueAt) : IDomainEvent
{
    public DateTime OccurredAt => BorrowedAt;
}

public sealed record BookReturned(
    LoanId LoanId,
    MemberId MemberId,
    BookId BookId,
    int DaysLate,
    Money Fine,
    DateTime ReturnedAt) : IDomainEvent
{
    public DateTime OccurredAt => ReturnedAt;
}

public sealed record FinesPaid(
    MemberId MemberId,
    Money AmountPaid,
    DateTime PaidAt) : IDomainEvent
{
    public DateTime OccurredAt => PaidAt;
}
