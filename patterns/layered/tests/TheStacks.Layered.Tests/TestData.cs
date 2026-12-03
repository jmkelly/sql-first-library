using Microsoft.EntityFrameworkCore;
using TheStacks.Layered.Domain.Entities;

namespace TheStacks.Layered.Tests;

internal static class TestData
{
    public static string NewSuffix() => Guid.NewGuid().ToString("N")[..10];

    public static async Task<int> CreateMemberAsync(
        SqliteFixture fixture,
        bool isActive = true)
    {
        var suffix = NewSuffix();

        return await fixture.WithDbAsync(async db =>
        {
            var member = new Member
            {
                FullName = $"Test Member {suffix}",
                Email = $"{suffix}@test.local",
                IsActive = isActive,
                JoinedAt = DateTime.UtcNow
            };

            db.Members.Add(member);
            await db.SaveChangesAsync();
            return member.MemberId;
        });
    }

    public static async Task<int> CreateBookAsync(SqliteFixture fixture)
    {
        var suffix = NewSuffix();

        return await fixture.WithDbAsync(async db =>
        {
            var book = new Book
            {
                Title = $"Test Book {suffix}",
                Author = "Test Author",
                Isbn = $"TEST-{suffix}",
                IsAvailable = true
            };

            db.Books.Add(book);
            await db.SaveChangesAsync();
            return book.BookId;
        });
    }

    public static Task<Book> GetBookAsync(SqliteFixture fixture, int bookId) =>
        fixture.WithDbAsync(db => db.Books
            .AsNoTracking()
            .SingleAsync(book => book.BookId == bookId));

    public static Task<Member> GetMemberAsync(SqliteFixture fixture, int memberId) =>
        fixture.WithDbAsync(db => db.Members
            .AsNoTracking()
            .SingleAsync(member => member.MemberId == memberId));

    public static Task<Loan> GetLoanAsync(SqliteFixture fixture, int loanId) =>
        fixture.WithDbAsync(db => db.Loans
            .AsNoTracking()
            .SingleAsync(loan => loan.LoanId == loanId));

    /// <summary>
    /// Moves a loan's due date into the past. Using midnight keeps the expected
    /// whole-day count deterministic despite datetime2(0) rounding.
    /// </summary>
    public static async Task MoveLoanIntoPastAsync(
        SqliteFixture fixture,
        int loanId,
        int daysLate)
    {
        var dueAt = DateTime.UtcNow.Date.AddDays(-daysLate);
        var borrowedAt = dueAt.AddDays(-14);

        await fixture.WithDbAsync(async db =>
        {
            var rows = await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE Loans SET BorrowedAt = {borrowedAt}, DueAt = {dueAt} WHERE LoanId = {loanId}");

            Assert.Equal(1, rows);
        });
    }
}
