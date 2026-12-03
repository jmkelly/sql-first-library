using System.Text.Json;
using Microsoft.Data.Sqlite;
using TheStacks.SqlFirst.Web.Data;

namespace TheStacks.SqlFirst.Tests;

[CollectionDefinition("database", DisableParallelization = true)]
public sealed class DatabaseCollection : ICollectionFixture<LibraryFixture>
{
}

[Collection("database")]
public sealed class LibraryRepositoryTests
{
    private readonly LibraryFixture _fixture;

    public LibraryRepositoryTests(LibraryFixture fixture)
    {
        _fixture = fixture;
    }

    private LibraryRepository Repository => _fixture.Repository;

    [Fact]
    public async Task BorrowHappyPath_ReturnsLoanAndMarksBookUnavailable()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();

        var loan = ParseObject(await Repository.BorrowBookAsync(memberId, bookId));

        Assert.True(loan.GetProperty("LoanId").GetInt32() > 0);
        Assert.Equal(memberId, loan.GetProperty("MemberId").GetInt32());
        Assert.Equal(bookId, loan.GetProperty("BookId").GetInt32());
        Assert.InRange(
            loan.GetProperty("DueAt").GetDateTime(),
            DateTime.UtcNow.AddDays(13),
            DateTime.UtcNow.AddDays(15));

        var book = await GetBookAsync(bookId);
        Assert.False(book.GetProperty("IsAvailable").GetBoolean());

        var listedLoan = Assert.Single(
            ParseArray(await Repository.GetLoansAsync(memberId)));
        Assert.Equal(loan.GetProperty("LoanId").GetInt32(), listedLoan.GetProperty("LoanId").GetInt32());
        Assert.True(
            !listedLoan.TryGetProperty("ReturnedAt", out var returnedAt)
            || returnedAt.ValueKind == JsonValueKind.Null);
    }

    [Fact]
    public async Task SecondBorrowOfSameBook_FailsWith400()
    {
        var firstMemberId = await CreateMemberAsync();
        var secondMemberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();

        await Repository.BorrowBookAsync(firstMemberId, bookId);

        var error = await Assert.ThrowsAsync<LibraryException>(
            () => Repository.BorrowBookAsync(secondMemberId, bookId));

        Assert.Equal(400, error.StatusCode);
        Assert.Contains("already on loan", error.Message);
    }

    [Fact]
    public async Task InactiveMember_FailsWith400()
    {
        var memberId = await CreateMemberAsync(isActive: false);
        var bookId = await CreateBookAsync();

        var error = await Assert.ThrowsAsync<LibraryException>(
            () => Repository.BorrowBookAsync(memberId, bookId));

        Assert.Equal(400, error.StatusCode);
        Assert.Contains("inactive", error.Message);
    }

    [Fact]
    public async Task FourthActiveLoan_FailsWith400()
    {
        var memberId = await CreateMemberAsync();
        var bookIds = new List<int>();
        for (var i = 0; i < 4; i++)
        {
            bookIds.Add(await CreateBookAsync());
        }

        await Repository.BorrowBookAsync(memberId, bookIds[0]);
        await Repository.BorrowBookAsync(memberId, bookIds[1]);
        await Repository.BorrowBookAsync(memberId, bookIds[2]);

        var error = await Assert.ThrowsAsync<LibraryException>(
            () => Repository.BorrowBookAsync(memberId, bookIds[3]));

        Assert.Equal(400, error.StatusCode);
        Assert.Contains("active loan limit", error.Message);
    }

    [Fact]
    public async Task OverdueReturn_ProducesDaysLateAndFine()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();
        var borrowed = ParseObject(await Repository.BorrowBookAsync(memberId, bookId));
        var loanId = borrowed.GetProperty("LoanId").GetInt32();

        await MoveLoanIntoPastAsync(loanId, daysLate: 5);

        var returned = ParseObject(await Repository.ReturnBookAsync(loanId));

        Assert.Equal(5, returned.GetProperty("DaysLate").GetInt32());
        Assert.Equal(2.50m, returned.GetProperty("FineAmount").GetDecimal());
        Assert.True(returned.TryGetProperty("ReturnedAt", out var returnedAt));
        Assert.NotEqual(JsonValueKind.Null, returnedAt.ValueKind);

        var loan = Assert.Single(ParseArray(await Repository.GetLoansAsync(memberId)));
        Assert.Equal(2.50m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.False(loan.GetProperty("FinePaid").GetBoolean());

        var member = await GetMemberAsync(memberId);
        Assert.Equal(2.50m, member.GetProperty("OutstandingFines").GetDecimal());

        var book = await GetBookAsync(bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task OnTimeReturn_HasNoFineAndIsMarkedPaid()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();
        var borrowed = ParseObject(await Repository.BorrowBookAsync(memberId, bookId));
        var loanId = borrowed.GetProperty("LoanId").GetInt32();

        var returned = ParseObject(await Repository.ReturnBookAsync(loanId));

        Assert.Equal(0, returned.GetProperty("DaysLate").GetInt32());
        Assert.Equal(0m, returned.GetProperty("FineAmount").GetDecimal());

        var loan = Assert.Single(ParseArray(await Repository.GetLoansAsync(memberId)));
        Assert.Equal(0m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.True(loan.GetProperty("FinePaid").GetBoolean());

        var book = await GetBookAsync(bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task UnpaidFine_BlocksBorrowing_AndPayingClearsIt()
    {
        var memberId = await CreateMemberAsync();
        var firstBookId = await CreateBookAsync();
        var secondBookId = await CreateBookAsync();

        var borrowed = ParseObject(await Repository.BorrowBookAsync(memberId, firstBookId));
        var loanId = borrowed.GetProperty("LoanId").GetInt32();
        await MoveLoanIntoPastAsync(loanId, daysLate: 3);

        var returned = ParseObject(await Repository.ReturnBookAsync(loanId));
        Assert.Equal(1.50m, returned.GetProperty("FineAmount").GetDecimal());

        var blocked = await Assert.ThrowsAsync<LibraryException>(
            () => Repository.BorrowBookAsync(memberId, secondBookId));
        Assert.Equal(400, blocked.StatusCode);
        Assert.Contains("unpaid fines", blocked.Message);

        var paid = ParseObject(await Repository.PayMemberFinesAsync(memberId));
        Assert.Equal(1.50m, paid.GetProperty("AmountPaid").GetDecimal());

        var member = await GetMemberAsync(memberId);
        Assert.Equal(0m, member.GetProperty("OutstandingFines").GetDecimal());

        var paidLoan = Assert.Single(
            ParseArray(await Repository.GetLoansAsync(memberId)),
            loan => loan.GetProperty("LoanId").GetInt32() == loanId);
        Assert.True(paidLoan.GetProperty("FinePaid").GetBoolean());

        var newLoan = ParseObject(await Repository.BorrowBookAsync(memberId, secondBookId));
        Assert.True(newLoan.GetProperty("LoanId").GetInt32() > 0);
    }

    [Fact]
    public async Task GetLoans_ReturnsEmptyArray_WhenMemberHasNoLoans()
    {
        var memberId = await CreateMemberAsync();

        Assert.Equal("[]", await Repository.GetLoansAsync(memberId));
    }

    [Fact]
    public async Task GetLoans_FiltersByMember()
    {
        var firstMemberId = await CreateMemberAsync();
        var secondMemberId = await CreateMemberAsync();
        var firstBookId = await CreateBookAsync();
        var secondBookId = await CreateBookAsync();

        var firstLoan = ParseObject(await Repository.BorrowBookAsync(firstMemberId, firstBookId));
        var secondLoan = ParseObject(await Repository.BorrowBookAsync(secondMemberId, secondBookId));

        var firstMemberLoans = ParseArray(await Repository.GetLoansAsync(firstMemberId));
        var onlyLoan = Assert.Single(firstMemberLoans);
        Assert.Equal(firstLoan.GetProperty("LoanId").GetInt32(), onlyLoan.GetProperty("LoanId").GetInt32());

        var allLoans = ParseArray(await Repository.GetLoansAsync(null));
        Assert.Contains(allLoans, loan =>
            loan.GetProperty("LoanId").GetInt32() == firstLoan.GetProperty("LoanId").GetInt32());
        Assert.Contains(allLoans, loan =>
            loan.GetProperty("LoanId").GetInt32() == secondLoan.GetProperty("LoanId").GetInt32());
    }

    [Fact]
    public async Task UnknownMemberBorrow_Returns404()
    {
        var bookId = await CreateBookAsync();

        var error = await Assert.ThrowsAsync<LibraryException>(
            () => Repository.BorrowBookAsync(999_999, bookId));

        Assert.Equal(404, error.StatusCode);
        Assert.Contains("Member not found", error.Message);
    }

    [Fact]
    public async Task UnknownBookBorrow_Returns404()
    {
        var memberId = await CreateMemberAsync();

        var error = await Assert.ThrowsAsync<LibraryException>(
            () => Repository.BorrowBookAsync(memberId, 999_999));

        Assert.Equal(404, error.StatusCode);
        Assert.Contains("Book not found", error.Message);
    }

    [Fact]
    public async Task UnknownLoanReturn_Returns404()
    {
        var error = await Assert.ThrowsAsync<LibraryException>(
            () => Repository.ReturnBookAsync(999_999));

        Assert.Equal(404, error.StatusCode);
        Assert.Contains("Loan not found", error.Message);
    }

    [Fact]
    public async Task UnknownMemberPayFines_Returns404()
    {
        var error = await Assert.ThrowsAsync<LibraryException>(
            () => Repository.PayMemberFinesAsync(999_999));

        Assert.Equal(404, error.StatusCode);
        Assert.Contains("Member not found", error.Message);
    }

    private async Task<JsonElement> GetBookAsync(int bookId)
    {
        var books = ParseArray(await Repository.GetBooksAsync());
        return Assert.Single(books, book => book.GetProperty("BookId").GetInt32() == bookId);
    }

    private async Task<JsonElement> GetMemberAsync(int memberId)
    {
        var members = ParseArray(await Repository.GetMembersAsync());
        return Assert.Single(members, member => member.GetProperty("MemberId").GetInt32() == memberId);
    }

    private async Task<int> CreateMemberAsync(bool isActive = true)
    {
        var suffix = Guid.NewGuid().ToString("N");

        await using var connection = new SqliteConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Members (FullName, Email, IsActive)
            VALUES (@FullName, @Email, @IsActive)
            RETURNING MemberId;
            """;
        command.Parameters.AddWithValue("@FullName", $"Test Member {suffix}");
        command.Parameters.AddWithValue("@Email", $"{suffix}@test.local");
        command.Parameters.AddWithValue("@IsActive", isActive);

        return (int)(long)(await command.ExecuteScalarAsync())!;
    }

    private async Task<int> CreateBookAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];

        await using var connection = new SqliteConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Books (Title, Author, Isbn, IsAvailable)
            VALUES (@Title, @Author, @Isbn, 1)
            RETURNING BookId;
            """;
        command.Parameters.AddWithValue("@Title", $"Test Book {suffix}");
        command.Parameters.AddWithValue("@Author", "Test Author");
        command.Parameters.AddWithValue("@Isbn", $"TEST-{suffix}");

        return (int)(long)(await command.ExecuteScalarAsync())!;
    }

    private async Task MoveLoanIntoPastAsync(int loanId, int daysLate)
    {
        await using var connection = new SqliteConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        var now = DateTime.UtcNow;
        command.CommandText = """
            UPDATE Loans
            SET BorrowedAt = @BorrowedAt,
                DueAt = @DueAt
            WHERE LoanId = @LoanId;
            """;
        command.Parameters.AddWithValue("@LoanId", loanId);
        command.Parameters.AddWithValue("@BorrowedAt", now.AddDays(-(daysLate + 14)).ToString("O"));
        command.Parameters.AddWithValue("@DueAt", now.AddDays(-daysLate).ToString("O"));

        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    private static JsonElement ParseObject(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static JsonElement[] ParseArray(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement
            .EnumerateArray()
            .Select(element => element.Clone())
            .ToArray();
    }
}
