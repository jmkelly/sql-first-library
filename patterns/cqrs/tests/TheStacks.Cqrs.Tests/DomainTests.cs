using TheStacks.Cqrs.Domain;

namespace TheStacks.Cqrs.Tests;

public sealed class LoanTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Borrow_SetsDueDateFromPolicy()
    {
        var loan = Loan.Borrow(memberId: 1, bookId: 2, Now, loanPeriodDays: 14);

        Assert.Equal(Now, loan.BorrowedAt);
        Assert.Equal(Now.AddDays(14), loan.DueAt);
        Assert.Null(loan.ReturnedAt);
        Assert.Equal(0m, loan.FineAmount);
        Assert.False(loan.FinePaid);
    }

    [Fact]
    public void ReturnOnTime_HasNoFineAndIsPaid()
    {
        var loan = Loan.Borrow(1, 2, Now, 14);

        var result = loan.Return(Now.AddDays(10), dailyFineRate: 0.50m);

        Assert.Equal(0, result.DaysLate);
        Assert.Equal(0m, result.FineAmount);
        Assert.Equal(Now.AddDays(10), result.ReturnedAt);
        Assert.True(loan.FinePaid);
    }

    [Fact]
    public void ReturnLate_AssessesWholeDaysAtTheDailyRate()
    {
        var loan = Loan.Borrow(1, 2, Now, 14);

        var result = loan.Return(Now.AddDays(19).AddHours(7), dailyFineRate: 0.50m);

        Assert.Equal(5, result.DaysLate);
        Assert.Equal(2.50m, result.FineAmount);
        Assert.False(loan.FinePaid);
        Assert.Equal(Now.AddDays(19).AddHours(7), loan.ReturnedAt);
    }

    [Fact]
    public void ReturnTwice_ThrowsTheDocumentedMessage()
    {
        var loan = Loan.Borrow(1, 2, Now, 14);
        loan.Return(Now.AddDays(1), 0.50m);

        var exception = Assert.Throws<DomainRuleException>(
            () => loan.Return(Now.AddDays(2), 0.50m));

        Assert.Equal("Loan has already been returned.", exception.Message);
    }

    [Fact]
    public void SettleFine_MarksTheLoanPaidAndReturnsTheAmount()
    {
        var loan = Loan.Borrow(1, 2, Now, 14);
        loan.Return(Now.AddDays(17), 0.50m);

        Assert.Equal(1.50m, loan.SettleFine());
        Assert.True(loan.FinePaid);
        Assert.Equal(0m, loan.SettleFine());
    }

    [Fact]
    public void Borrow_RejectsNonPositiveLoanPeriod()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Loan.Borrow(1, 2, Now, 0));
    }
}

public sealed class MemberTests
{
    [Fact]
    public void InactiveMember_CannotBorrow()
    {
        var member = new Member("Inactive", "inactive@example.com", false, DateTime.UtcNow);

        var exception = Assert.Throws<DomainRuleException>(member.EnsureActive);

        Assert.Equal("Member is inactive.", exception.Message);
    }

    [Fact]
    public void ActiveLoanLimit_IsEnforced()
    {
        var member = new Member("Ada", "ada@example.com", true, DateTime.UtcNow);

        var exception = Assert.Throws<DomainRuleException>(
            () => member.EnsureCanBorrow(activeLoans: 3, outstandingFines: 0m, maxActiveLoans: 3));

        Assert.Equal("Member has reached the active loan limit.", exception.Message);
    }

    [Fact]
    public void UnpaidFines_BlockBorrowing()
    {
        var member = new Member("Ada", "ada@example.com", true, DateTime.UtcNow);

        var exception = Assert.Throws<DomainRuleException>(
            () => member.EnsureCanBorrow(activeLoans: 0, outstandingFines: 0.50m, maxActiveLoans: 3));

        Assert.Equal("Member has unpaid fines.", exception.Message);
    }

    [Fact]
    public void SettleFines_SumsAndPaysOnlyUnpaidReturnedLoans()
    {
        var member = new Member("Ada", "ada@example.com", true, DateTime.UtcNow);

        var first = Loan.Borrow(member.MemberId, 1, DateTime.UtcNow.AddDays(-20), 14);
        first.Return(DateTime.UtcNow.AddDays(-4), 0.50m);

        var second = Loan.Borrow(member.MemberId, 2, DateTime.UtcNow.AddDays(-18), 14);
        second.Return(DateTime.UtcNow.AddDays(-1), 0.50m);

        var onTime = Loan.Borrow(member.MemberId, 3, DateTime.UtcNow.AddDays(-2), 14);
        onTime.Return(DateTime.UtcNow, 0.50m);

        var amount = member.SettleFines([first, second, onTime]);

        Assert.Equal(2.50m, amount);
        Assert.True(first.FinePaid);
        Assert.True(second.FinePaid);
        Assert.True(onTime.FinePaid);
    }
}

public sealed class BookTests
{
    [Fact]
    public void AvailableBook_CanBeBorrowedAndReturned()
    {
        var book = new Book("Title", "Author", "ISBN", isAvailable: true);

        book.MarkBorrowed();
        Assert.False(book.IsAvailable);

        book.MarkReturned();
        Assert.True(book.IsAvailable);
    }

    [Fact]
    public void UnavailableBook_CannotBeBorrowed()
    {
        var book = new Book("Title", "Author", "ISBN", isAvailable: false);

        var exception = Assert.Throws<DomainRuleException>(book.MarkBorrowed);

        Assert.Equal("Book is already on loan.", exception.Message);
    }
}
