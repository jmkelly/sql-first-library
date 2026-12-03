using TheStacks.Ddd.Domain.Catalog;
using TheStacks.Ddd.Domain.Events;
using TheStacks.Ddd.Domain.Lending;
using TheStacks.Ddd.Domain.Members;

namespace TheStacks.Ddd.Tests.Unit;

public sealed class LoanTests
{
    private static readonly DateTime Now = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
    private static readonly MemberId Member = new(7);
    private static readonly BookId Book = new(11);

    [Fact]
    public void BorrowingSetsTheDueDateAndRecordsAnEvent()
    {
        var loan = Loan.Borrow(Member, Book, Now);

        Assert.Equal(Now, loan.BorrowedAt);
        Assert.Equal(Now.AddDays(LibraryPolicy.Default.LoanPeriodDays), loan.DueAt.Value);
        Assert.True(loan.IsActive);
        Assert.Equal(Money.Zero, loan.Fine);
        Assert.False(loan.FinePaid);

        var domainEvent = Assert.IsType<BookBorrowed>(Assert.Single(loan.DomainEvents));
        Assert.Equal(Member, domainEvent.MemberId);
        Assert.Equal(Book, domainEvent.BookId);
        Assert.Equal(Now.AddDays(14), domainEvent.DueAt.Value);
        Assert.Equal(Now, domainEvent.OccurredAt);
    }

    [Fact]
    public void OverdueReturnComputesDaysLateAndFine()
    {
        var loan = Loan.Borrow(Member, Book, Now);
        loan.ClearDomainEvents();

        var returned = loan.Return(Now.AddDays(19));

        Assert.Equal(5, returned.DaysLate);
        Assert.Equal(new Money(2.50m), returned.Fine);
        Assert.Equal(Now.AddDays(19), returned.ReturnedAt);
        Assert.Equal(new Money(2.50m), loan.Fine);
        Assert.False(loan.FinePaid);
        Assert.False(loan.IsActive);

        var domainEvent = Assert.IsType<BookReturned>(Assert.Single(loan.DomainEvents));
        Assert.Equal(5, domainEvent.DaysLate);
        Assert.Equal(new Money(2.50m), domainEvent.Fine);
    }

    [Fact]
    public void OnTimeReturnHasZeroFineAndIsRecordedPaid()
    {
        var loan = Loan.Borrow(Member, Book, Now);

        var returned = loan.Return(Now.AddDays(14).AddHours(-1));

        Assert.Equal(0, returned.DaysLate);
        Assert.Equal(Money.Zero, returned.Fine);
        Assert.Equal(Money.Zero, loan.Fine);
        Assert.True(loan.FinePaid);
    }

    [Fact]
    public void DueDateCountsWholeUtcCalendarDays()
    {
        var dueDate = DueDate.From(new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc));

        Assert.Equal(0, dueDate.DaysLateAt(new DateTime(2026, 12, 17, 23, 59, 0, DateTimeKind.Utc)));
        Assert.Equal(1, dueDate.DaysLateAt(new DateTime(2026, 12, 18, 0, 1, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public void ReturningTwiceIsRejected()
    {
        var loan = Loan.Borrow(Member, Book, Now);
        loan.Return(Now.AddDays(1));

        var error = Assert.Throws<LoanAlreadyReturnedException>(
            () => loan.Return(Now.AddDays(2)));

        Assert.Equal("Loan has already been returned.", error.Message);
    }

    [Fact]
    public void PayingTheFineClearsTheLoanBalance()
    {
        var loan = Loan.Borrow(Member, Book, Now);
        loan.Return(Now.AddDays(19));

        var paid = loan.PayFine();

        Assert.Equal(new Money(2.50m), paid);
        Assert.True(loan.FinePaid);
        Assert.Equal(Money.Zero, loan.PayFine());
    }
}
