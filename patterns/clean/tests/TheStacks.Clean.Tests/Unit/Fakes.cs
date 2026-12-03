using TheStacks.Clean.Application.Abstractions;
using TheStacks.Clean.Application.Abstractions.Persistence;
using TheStacks.Clean.Application.Models;
using TheStacks.Clean.Application.UseCases;
using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Tests.Unit;

internal sealed class FixedClock(DateTime utcNow) : IClock
{
    public DateTime UtcNow { get; set; } = utcNow;
}

internal sealed class FakeBookRepository : IBookRepository
{
    public List<Book> Items { get; } = [];

    public Task<IReadOnlyList<Book>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Book>>(Items.OrderBy(book => book.Title).ToList());

    public Task<Book?> FindAsync(int bookId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.SingleOrDefault(book => book.BookId == bookId));
}

internal sealed class FakeMemberRepository : IMemberRepository
{
    public List<Member> Items { get; } = [];

    public Task<IReadOnlyList<Member>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Member>>(Items.OrderBy(member => member.FullName).ToList());

    public Task<Member?> FindAsync(int memberId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.SingleOrDefault(member => member.MemberId == memberId));
}

internal sealed class FakeLoanRepository(FakeBookRepository books, FakeMemberRepository members)
    : ILoanRepository
{
    public List<Loan> Items { get; } = [];

    public Task<IReadOnlyList<LoanRecord>> ListAsync(
        int? memberId,
        CancellationToken cancellationToken = default)
    {
        var records = Items
            .Where(loan => memberId is null || loan.MemberId == memberId)
            .OrderByDescending(loan => loan.BorrowedAt)
            .Select(loan =>
            {
                var member = members.Items.Single(item => item.MemberId == loan.MemberId);
                var book = books.Items.Single(item => item.BookId == loan.BookId);

                return new LoanRecord(
                    loan.LoanId,
                    loan.MemberId,
                    member.FullName,
                    loan.BookId,
                    book.Title,
                    loan.BorrowedAt,
                    loan.DueAt,
                    loan.ReturnedAt,
                    loan.FineAmount,
                    loan.FinePaid);
            })
            .ToArray();

        return Task.FromResult<IReadOnlyList<LoanRecord>>(records);
    }

    public Task<Loan?> FindAsync(int loanId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.SingleOrDefault(loan => loan.LoanId == loanId));

    public Task AddAsync(Loan loan, CancellationToken cancellationToken = default)
    {
        Items.Add(loan);
        return Task.CompletedTask;
    }

    public Task<int> CountActiveAsync(int memberId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.Count(loan => loan.MemberId == memberId && loan.ReturnedAt is null));

    public Task<decimal> GetOutstandingFineTotalAsync(
        int memberId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Items
            .Where(loan => loan.MemberId == memberId && loan.ReturnedAt is not null && !loan.FinePaid)
            .Sum(loan => loan.FineAmount));

    public Task<IReadOnlyList<Loan>> ListUnpaidReturnedFinesAsync(
        int memberId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Loan>>(Items
            .Where(loan => loan.MemberId == memberId && loan.ReturnedAt is not null && !loan.FinePaid)
            .ToList());

    public Task<IReadOnlyDictionary<int, MemberLoanStats>> GetStatsAsync(
        CancellationToken cancellationToken = default)
    {
        var stats = Items
            .GroupBy(loan => loan.MemberId)
            .ToDictionary(
                group => group.Key,
                group => new MemberLoanStats(
                    group.Count(loan => loan.ReturnedAt is null),
                    group
                        .Where(loan => loan.ReturnedAt is not null && !loan.FinePaid)
                        .Sum(loan => loan.FineAmount)));

        return Task.FromResult<IReadOnlyDictionary<int, MemberLoanStats>>(stats);
    }
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    public int TransactionCount { get; private set; }

    public bool Committed { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveCount++;
        return Task.FromResult(0);
    }

    public Task<IUnitOfWorkTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default)
    {
        TransactionCount++;
        return Task.FromResult<IUnitOfWorkTransaction>(new FakeTransaction(this));
    }

    private sealed class FakeTransaction(FakeUnitOfWork owner) : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            owner.Committed = true;
            return Task.CompletedTask;
        }

        public Task RollbackAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>
/// A small in-memory world for the use-case tests. It contains no EF Core and
/// no HTTP, which is the point: the application layer only needs its ports.
/// </summary>
internal sealed class FakeWorld
{
    public static readonly DateTime Now = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

    private int _nextBookId = 1;
    private int _nextMemberId = 1;
    private int _nextLoanId = 1;

    public FakeWorld()
    {
        Loans = new FakeLoanRepository(Books, Members);
    }

    public LibraryPolicy Policy => LibraryPolicy.Default;

    public FixedClock Clock { get; } = new(Now);

    public FakeBookRepository Books { get; } = new();

    public FakeMemberRepository Members { get; } = new();

    public FakeLoanRepository Loans { get; }

    public FakeUnitOfWork UnitOfWork { get; } = new();

    public GetBooks GetBooks() => new(Books);

    public GetMembers GetMembers() => new(Members, Loans);

    public GetLoans GetLoans() => new(Loans, Clock);

    public BorrowBook BorrowBook() => new(Books, Members, Loans, UnitOfWork, Clock, Policy);

    public ReturnBook ReturnBook() => new(Books, Loans, UnitOfWork, Clock, Policy);

    public PayFines PayFines() => new(Members, Loans, UnitOfWork);

    public Member AddMember(string fullName = "Test Member", bool isActive = true)
    {
        var member = Member.Rehydrate(
            _nextMemberId++,
            fullName,
            $"member{_nextMemberId}@test.local",
            isActive,
            Now.AddDays(-30));

        Members.Items.Add(member);
        return member;
    }

    public Book AddBook(string title = "Test Book", bool isAvailable = true)
    {
        var book = Book.Rehydrate(
            _nextBookId++,
            title,
            "Test Author",
            $"TEST-{_nextBookId}",
            isAvailable);

        Books.Items.Add(book);
        return book;
    }

    public Loan AddActiveLoan(Member member, Book book, DateTime? borrowedAt = null)
    {
        var borrowed = borrowedAt ?? Now.AddDays(-1);
        var loan = Loan.Rehydrate(
            _nextLoanId++,
            member.MemberId,
            book.BookId,
            borrowed,
            borrowed.AddDays(Policy.LoanPeriodDays),
            null,
            0m,
            false);

        Loans.Items.Add(loan);

        if (book.IsAvailable)
        {
            book.MarkBorrowed();
        }

        return loan;
    }

    public Loan AddReturnedUnpaidLoan(
        Member member,
        Book book,
        decimal fineAmount,
        int daysLate = 3)
    {
        var borrowed = Now.AddDays(-(Policy.LoanPeriodDays + daysLate));
        var loan = Loan.Rehydrate(
            _nextLoanId++,
            member.MemberId,
            book.BookId,
            borrowed,
            borrowed.AddDays(Policy.LoanPeriodDays),
            Now,
            fineAmount,
            false);

        Loans.Items.Add(loan);
        return loan;
    }
}
