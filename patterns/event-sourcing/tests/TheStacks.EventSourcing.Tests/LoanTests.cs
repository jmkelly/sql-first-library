using TheStacks.EventSourcing.Domain;
using TheStacks.EventSourcing.Domain.Events;

namespace TheStacks.EventSourcing.Tests;

public sealed class LoanTests
{
    private static readonly DateTime BorrowedAt = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Borrow_SetsDueDateAndOneUncommittedEvent()
    {
        var loan = CreateBorrowed();

        Assert.Equal(new LoanId(7), loan.Id);
        Assert.Equal(new MemberId(2), loan.MemberId);
        Assert.Equal(new BookId(3), loan.BookId);
        Assert.Equal(BorrowedAt, loan.BorrowedAt);
        Assert.Equal(BorrowedAt.AddDays(14), loan.DueAt);
        Assert.Equal(1, loan.Version);
        Assert.False(loan.IsReturned);

        var borrowed = Assert.IsType<LoanBorrowed>(Assert.Single(loan.UncommittedEvents));
        Assert.Equal(2, borrowed.MemberId);
        Assert.Equal(3, borrowed.BookId);
        Assert.Equal(BorrowedAt, borrowed.BorrowedAt);
        Assert.Equal(BorrowedAt.AddDays(14), borrowed.DueAt);
    }

    [Fact]
    public void Rehydrate_RestoresBorrowedStateWithoutUncommittedEvents()
    {
        var source = CreateBorrowed();
        var rehydrated = Loan.Rehydrate(new LoanId(7), source.UncommittedEvents);

        Assert.Equal(source.MemberId, rehydrated.MemberId);
        Assert.Equal(source.BookId, rehydrated.BookId);
        Assert.Equal(source.BorrowedAt, rehydrated.BorrowedAt);
        Assert.Equal(source.DueAt, rehydrated.DueAt);
        Assert.Equal(1, rehydrated.Version);
        Assert.Empty(rehydrated.UncommittedEvents);
    }

    [Fact]
    public void Return_OnTime_HasZeroFineAndIsRecordedPaid()
    {
        var loan = CreateRehydrated();
        var returned = loan.Return(BorrowedAt.AddDays(7), 0.50m);

        Assert.Equal(0, returned.DaysLate);
        Assert.Equal(0m, returned.FineAmount);
        Assert.Equal(BorrowedAt.AddDays(7), returned.ReturnedAt);
        Assert.True(loan.IsReturned);
        Assert.True(loan.FinePaid);
        Assert.Equal(2, loan.Version);

        var rehydrated = Loan.Rehydrate(
            new LoanId(7),
            [.. CreateBorrowed().UncommittedEvents, returned]);
        Assert.True(rehydrated.FinePaid);
        Assert.Equal(0m, rehydrated.FineAmount.Amount);
    }

    [Fact]
    public void Return_Overdue_AssessesWholeDaysAtTheDailyRate()
    {
        var loan = CreateRehydrated();
        var returned = loan.Return(BorrowedAt.AddDays(19), 0.50m);

        Assert.Equal(5, returned.DaysLate);
        Assert.Equal(2.50m, returned.FineAmount);
        Assert.False(loan.FinePaid);
        Assert.Equal(2, loan.Version);

        var rehydrated = Loan.Rehydrate(
            new LoanId(7),
            [.. CreateBorrowed().UncommittedEvents, returned]);
        Assert.Equal(5, rehydrated.DaysLate);
        Assert.Equal(2.50m, rehydrated.FineAmount.Amount);
        Assert.False(rehydrated.FinePaid);
    }

    [Fact]
    public void Return_Twice_ThrowsTheContractMessage()
    {
        var loan = CreateRehydrated();
        loan.Return(BorrowedAt.AddDays(15), 0.50m);

        var exception = Assert.Throws<LoanAlreadyReturnedException>(
            () => loan.Return(BorrowedAt.AddDays(16), 0.50m));

        Assert.Equal("Loan has already been returned.", exception.Message);
        Assert.Equal(LibraryErrorKind.RuleViolation, exception.Kind);
    }

    [Fact]
    public void PayFine_AfterOverdueReturn_AppendsLoanFinePaid()
    {
        var loan = CreateRehydrated();
        var returned = loan.Return(BorrowedAt.AddDays(19), 0.50m);
        var paid = loan.PayFine(BorrowedAt.AddDays(20));

        Assert.True(loan.FinePaid);
        Assert.Equal(3, loan.Version);
        Assert.IsType<LoanFinePaid>(paid);

        var rehydrated = Loan.Rehydrate(
            new LoanId(7),
            [.. CreateBorrowed().UncommittedEvents, returned, paid]);
        Assert.True(rehydrated.FinePaid);
        Assert.Equal(2.50m, rehydrated.FineAmount.Amount);
    }

    [Fact]
    public void PayFine_OnAZeroFineLoan_Throws()
    {
        var loan = CreateRehydrated();
        loan.Return(BorrowedAt.AddDays(1), 0.50m);

        var exception = Assert.Throws<InvalidLoanOperationException>(
            () => loan.PayFine(BorrowedAt.AddDays(2)));

        Assert.Equal("Loan fine has already been paid.", exception.Message);
    }

    [Fact]
    public void Rehydrate_EmptyStream_IsRejected()
    {
        Assert.Throws<InvalidOperationException>(
            () => Loan.Rehydrate(new LoanId(7), []));
    }

    [Fact]
    public void Rehydrate_ForeignEvent_IsRejected()
    {
        Assert.Throws<InvalidOperationException>(
            () => Loan.Rehydrate(
                new LoanId(7),
                [new BookAdded(1, "A", "B", "C")]));
    }

    [Fact]
    public void Rehydrate_ReturnBeforeBorrow_IsRejected()
    {
        Assert.Throws<InvalidOperationException>(
            () => Loan.Rehydrate(
                new LoanId(7),
                [new LoanReturned(BorrowedAt.AddDays(1), 0, 0m)]));
    }

    private static Loan CreateBorrowed() =>
        Loan.Borrow(new LoanId(7), new MemberId(2), new BookId(3), BorrowedAt, 14);

    private static Loan CreateRehydrated() =>
        Loan.Rehydrate(new LoanId(7), CreateBorrowed().UncommittedEvents);
}
