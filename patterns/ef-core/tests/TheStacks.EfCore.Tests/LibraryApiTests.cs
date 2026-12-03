using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheStacks.EfCore.Web.Data;
using TheStacks.EfCore.Web.Models;

namespace TheStacks.EfCore.Tests;

[CollectionDefinition("database", DisableParallelization = true)]
public sealed class DatabaseCollection : ICollectionFixture<SqliteFixture>
{
}

[Collection("database")]
public sealed class LibraryApiTests
{
    private readonly SqliteFixture _fixture;

    public LibraryApiTests(SqliteFixture fixture)
    {
        _fixture = fixture;
    }

    private HttpClient Client => _fixture.Client;

    [Fact]
    public async Task MetadataAndHealth_ReturnTheContractShape()
    {
        var root = await GetJsonAsync("/");
        Assert.Equal("ef-core", root.GetProperty("pattern").GetString());
        Assert.Equal(
            "http://localhost:5080/?pattern=ef-core",
            root.GetProperty("hub").GetString());

        var health = await GetJsonAsync("/api/health");
        Assert.Equal("ok", health.GetProperty("status").GetString());
        Assert.Equal("StacksEfCore", health.GetProperty("database").GetString());
        Assert.Equal("ef-core", health.GetProperty("pattern").GetString());

        var meta = await GetJsonAsync("/api/meta");
        Assert.Equal("ef-core", meta.GetProperty("slug").GetString());
        Assert.Equal("EF Core", meta.GetProperty("name").GetString());
        Assert.Equal("ORM-first", meta.GetProperty("family").GetString());
        Assert.Equal(5083, meta.GetProperty("port").GetInt32());
        Assert.Equal(
            "A model, mapped and tracked.",
            meta.GetProperty("tagline").GetString());
        Assert.Equal("StacksEfCore", meta.GetProperty("database").GetString());
        Assert.Equal("patterns/ef-core", meta.GetProperty("source").GetString());
    }

    [Fact]
    public async Task Books_UsePascalCaseAndAreOrderedByTitle()
    {
        var books = await GetJsonArrayAsync("/api/books");

        Assert.NotEmpty(books);
        Assert.All(books, book =>
        {
            Assert.True(book.TryGetProperty("BookId", out _));
            Assert.True(book.TryGetProperty("Title", out _));
            Assert.True(book.TryGetProperty("Author", out _));
            Assert.True(book.TryGetProperty("Isbn", out _));
            Assert.True(book.TryGetProperty("IsAvailable", out _));
            Assert.False(book.TryGetProperty("bookId", out _));
        });

        var titles = books
            .Select(book => book.GetProperty("Title").GetString()!)
            .ToList();

        Assert.Equal(
            titles.OrderBy(title => title, StringComparer.OrdinalIgnoreCase),
            titles);
    }

    [Fact]
    public async Task Reads_ReturnPascalCaseMemberAndLoanProperties()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();
        var borrowed = await BorrowAsync(memberId, bookId);
        var loanId = borrowed.GetProperty("LoanId").GetInt32();

        var member = await GetMemberAsync(memberId);
        Assert.True(member.TryGetProperty("MemberId", out _));
        Assert.True(member.TryGetProperty("FullName", out _));
        Assert.True(member.TryGetProperty("Email", out _));
        Assert.True(member.TryGetProperty("IsActive", out _));
        Assert.True(member.TryGetProperty("JoinedAt", out var joinedAt));
        Assert.True(member.TryGetProperty("ActiveLoans", out _));
        Assert.True(member.TryGetProperty("OutstandingFines", out _));
        Assert.False(member.TryGetProperty("memberId", out _));
        Assert.Equal(DateTimeKind.Utc, joinedAt.GetDateTime().Kind);

        var loan = Assert.Single(
            await GetLoansAsync(memberId),
            candidate => candidate.GetProperty("LoanId").GetInt32() == loanId);

        Assert.True(loan.TryGetProperty("LoanId", out _));
        Assert.True(loan.TryGetProperty("MemberId", out _));
        Assert.True(loan.TryGetProperty("MemberName", out _));
        Assert.True(loan.TryGetProperty("BookId", out _));
        Assert.True(loan.TryGetProperty("BookTitle", out _));
        Assert.True(loan.TryGetProperty("BorrowedAt", out _));
        Assert.True(loan.TryGetProperty("DueAt", out _));
        Assert.True(loan.TryGetProperty("ReturnedAt", out var returnedAt));
        Assert.True(loan.TryGetProperty("FineAmount", out _));
        Assert.True(loan.TryGetProperty("FinePaid", out _));
        Assert.True(loan.TryGetProperty("DaysOverdue", out _));
        Assert.False(loan.TryGetProperty("loanId", out _));
        Assert.Equal(JsonValueKind.Null, returnedAt.ValueKind);
    }

    [Fact]
    public async Task BorrowHappyPath_Returns201AndMarksBookUnavailable()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();

        var borrowed = await BorrowAsync(memberId, bookId);

        Assert.True(borrowed.GetProperty("LoanId").GetInt32() > 0);
        Assert.Equal(memberId, borrowed.GetProperty("MemberId").GetInt32());
        Assert.Equal(bookId, borrowed.GetProperty("BookId").GetInt32());
        Assert.True(borrowed.TryGetProperty("DueAt", out var dueAtElement));

        var dueAt = dueAtElement.GetDateTime();
        Assert.Equal(DateTimeKind.Utc, dueAt.Kind);
        Assert.InRange(
            dueAt,
            DateTime.UtcNow.AddDays(13),
            DateTime.UtcNow.AddDays(15));

        var book = await GetBookAsync(bookId);
        Assert.False(book.GetProperty("IsAvailable").GetBoolean());

        var loan = Assert.Single(await GetLoansAsync(memberId));
        Assert.Equal(borrowed.GetProperty("LoanId").GetInt32(), loan.GetProperty("LoanId").GetInt32());
        Assert.Equal(JsonValueKind.Null, loan.GetProperty("ReturnedAt").ValueKind);
        Assert.Equal(0m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.False(loan.GetProperty("FinePaid").GetBoolean());
    }

    [Fact]
    public async Task SecondBorrowOfSameBook_Returns400()
    {
        var firstMemberId = await CreateMemberAsync();
        var secondMemberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();

        await BorrowAsync(firstMemberId, bookId);

        using var response = await Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId = secondMemberId, bookId });

        await AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "Book is already on loan.");
    }

    [Fact]
    public async Task InactiveMember_Returns400()
    {
        var memberId = await CreateMemberAsync(isActive: false);
        var bookId = await CreateBookAsync();

        using var response = await Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId, bookId });

        await AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "Member is inactive.");
    }

    [Fact]
    public async Task FourthActiveLoan_Returns400()
    {
        var memberId = await CreateMemberAsync();
        var bookIds = new List<int>();
        for (var index = 0; index < 4; index++)
        {
            bookIds.Add(await CreateBookAsync());
        }

        await BorrowAsync(memberId, bookIds[0]);
        await BorrowAsync(memberId, bookIds[1]);
        await BorrowAsync(memberId, bookIds[2]);

        using var response = await Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId, bookId = bookIds[3] });

        await AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "Member has reached the active loan limit.");

        var member = await GetMemberAsync(memberId);
        Assert.Equal(3, member.GetProperty("ActiveLoans").GetInt32());
    }

    [Fact]
    public async Task OverdueReturn_AssessesDaysLateAndFine()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();
        var loanId = (await BorrowAsync(memberId, bookId))
            .GetProperty("LoanId")
            .GetInt32();

        await MoveLoanIntoPastAsync(loanId, daysLate: 5);

        using var response = await Client.PostAsync(
            $"/api/loans/{loanId}/return",
            content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var returned = await ReadJsonAsync(response);

        Assert.Equal(loanId, returned.GetProperty("LoanId").GetInt32());
        Assert.Equal(5, returned.GetProperty("DaysLate").GetInt32());
        Assert.Equal(2.50m, returned.GetProperty("FineAmount").GetDecimal());
        Assert.Equal(
            DateTimeKind.Utc,
            returned.GetProperty("ReturnedAt").GetDateTime().Kind);

        var loan = await GetLoanAsync(memberId, loanId);
        Assert.Equal(2.50m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.False(loan.GetProperty("FinePaid").GetBoolean());
        Assert.Equal(0, loan.GetProperty("DaysOverdue").GetInt32());

        var member = await GetMemberAsync(memberId);
        Assert.Equal(2.50m, member.GetProperty("OutstandingFines").GetDecimal());

        var book = await GetBookAsync(bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task OnTimeReturn_HasZeroFineAndIsRecordedPaid()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();
        var loanId = (await BorrowAsync(memberId, bookId))
            .GetProperty("LoanId")
            .GetInt32();

        using var response = await Client.PostAsync(
            $"/api/loans/{loanId}/return",
            content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var returned = await ReadJsonAsync(response);

        Assert.Equal(0, returned.GetProperty("DaysLate").GetInt32());
        Assert.Equal(0m, returned.GetProperty("FineAmount").GetDecimal());

        var loan = await GetLoanAsync(memberId, loanId);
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

        var loanId = (await BorrowAsync(memberId, firstBookId))
            .GetProperty("LoanId")
            .GetInt32();

        await MoveLoanIntoPastAsync(loanId, daysLate: 3);

        using (var returnedResponse = await Client.PostAsync(
            $"/api/loans/{loanId}/return",
            content: null))
        {
            Assert.Equal(HttpStatusCode.OK, returnedResponse.StatusCode);
            var returned = await ReadJsonAsync(returnedResponse);
            Assert.Equal(3, returned.GetProperty("DaysLate").GetInt32());
            Assert.Equal(1.50m, returned.GetProperty("FineAmount").GetDecimal());
        }

        using (var blockedResponse = await Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId, bookId = secondBookId }))
        {
            await AssertErrorAsync(
                blockedResponse,
                HttpStatusCode.BadRequest,
                "Member has unpaid fines.");
        }

        using (var payResponse = await Client.PostAsync(
            $"/api/members/{memberId}/pay-fines",
            content: null))
        {
            Assert.Equal(HttpStatusCode.OK, payResponse.StatusCode);
            var paid = await ReadJsonAsync(payResponse);
            Assert.Equal(memberId, paid.GetProperty("MemberId").GetInt32());
            Assert.Equal(1.50m, paid.GetProperty("AmountPaid").GetDecimal());
        }

        var member = await GetMemberAsync(memberId);
        Assert.Equal(0m, member.GetProperty("OutstandingFines").GetDecimal());

        var paidLoan = await GetLoanAsync(memberId, loanId);
        Assert.True(paidLoan.GetProperty("FinePaid").GetBoolean());

        var newLoan = await BorrowAsync(memberId, secondBookId);
        Assert.True(newLoan.GetProperty("LoanId").GetInt32() > 0);
    }

    [Fact]
    public async Task UnknownMember_Returns404ForBorrowAndPayFines()
    {
        var bookId = await CreateBookAsync();
        var unknownMemberId = int.MaxValue;

        using (var borrowResponse = await Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId = unknownMemberId, bookId }))
        {
            await AssertErrorAsync(
                borrowResponse,
                HttpStatusCode.NotFound,
                "Member not found.");
        }

        using var payResponse = await Client.PostAsync(
            $"/api/members/{unknownMemberId}/pay-fines",
            content: null);

        await AssertErrorAsync(
            payResponse,
            HttpStatusCode.NotFound,
            "Member not found.");
    }

    [Fact]
    public async Task UnknownBook_Returns404()
    {
        var memberId = await CreateMemberAsync();

        using var response = await Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId, bookId = int.MaxValue });

        await AssertErrorAsync(
            response,
            HttpStatusCode.NotFound,
            "Book not found.");
    }

    [Fact]
    public async Task UnknownLoan_Returns404()
    {
        using var response = await Client.PostAsync(
            $"/api/loans/{int.MaxValue}/return",
            content: null);

        await AssertErrorAsync(
            response,
            HttpStatusCode.NotFound,
            "Loan not found.");
    }

    [Fact]
    public async Task GetLoans_FiltersByMemberAndReturnsEmptyArray()
    {
        var firstMemberId = await CreateMemberAsync();
        var secondMemberId = await CreateMemberAsync();
        var firstBookId = await CreateBookAsync();
        var secondBookId = await CreateBookAsync();

        var firstLoanId = (await BorrowAsync(firstMemberId, firstBookId))
            .GetProperty("LoanId")
            .GetInt32();
        var secondLoanId = (await BorrowAsync(secondMemberId, secondBookId))
            .GetProperty("LoanId")
            .GetInt32();

        var filtered = await GetLoansAsync(firstMemberId);
        Assert.All(
            filtered,
            loan => Assert.Equal(
                firstMemberId,
                loan.GetProperty("MemberId").GetInt32()));
        Assert.Contains(
            filtered,
            loan => loan.GetProperty("LoanId").GetInt32() == firstLoanId);
        Assert.DoesNotContain(
            filtered,
            loan => loan.GetProperty("LoanId").GetInt32() == secondLoanId);

        var allLoans = await GetJsonArrayAsync("/api/loans");
        Assert.Contains(
            allLoans,
            loan => loan.GetProperty("LoanId").GetInt32() == firstLoanId);
        Assert.Contains(
            allLoans,
            loan => loan.GetProperty("LoanId").GetInt32() == secondLoanId);

        var memberWithoutLoans = await CreateMemberAsync();
        Assert.Empty(await GetLoansAsync(memberWithoutLoans));
    }

    [Fact]
    public async Task MalformedJson_Returns400()
    {
        using var content = new StringContent(
            "{ \"memberId\": ",
            Encoding.UTF8,
            "application/json");
        using var response = await Client.PostAsync("/api/loans", content);

        await AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "Invalid request body.");
    }

    [Fact]
    public async Task ReturningTheSameLoanTwice_Returns400()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();
        var loanId = (await BorrowAsync(memberId, bookId))
            .GetProperty("LoanId")
            .GetInt32();

        using (var firstReturn = await Client.PostAsync(
            $"/api/loans/{loanId}/return",
            content: null))
        {
            Assert.Equal(HttpStatusCode.OK, firstReturn.StatusCode);
        }

        using var secondReturn = await Client.PostAsync(
            $"/api/loans/{loanId}/return",
            content: null);

        await AssertErrorAsync(
            secondReturn,
            HttpStatusCode.BadRequest,
            "Loan has already been returned.");
    }

    [Fact]
    public async Task ConcurrentBorrowOfSameBook_OnlyOneLoanIsCreated()
    {
        var firstMemberId = await CreateMemberAsync();
        var secondMemberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();

        var responses = await Task.WhenAll(
            Client.PostAsJsonAsync(
                "/api/loans",
                new { memberId = firstMemberId, bookId }),
            Client.PostAsJsonAsync(
                "/api/loans",
                new { memberId = secondMemberId, bookId }));

        try
        {
            var winner = Assert.Single(
                responses,
                response => response.StatusCode == HttpStatusCode.Created);
            var loser = Assert.Single(
                responses,
                response => response.StatusCode == HttpStatusCode.BadRequest);

            await AssertErrorAsync(
                loser,
                HttpStatusCode.BadRequest,
                "Book is already on loan.");

            var winnerBody = await ReadJsonAsync(winner);
            Assert.Equal(bookId, winnerBody.GetProperty("BookId").GetInt32());
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }

        await using var scope = _fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        var activeLoans = await db.Loans.CountAsync(
            loan => loan.BookId == bookId && loan.ReturnedAt == null);

        Assert.Equal(1, activeLoans);
    }

    private async Task<JsonElement> BorrowAsync(int memberId, int bookId)
    {
        using var response = await Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId, bookId });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadJsonAsync(response);
    }

    private async Task<JsonElement> GetBookAsync(int bookId)
    {
        var books = await GetJsonArrayAsync("/api/books");
        return Assert.Single(
            books,
            book => book.GetProperty("BookId").GetInt32() == bookId);
    }

    private async Task<JsonElement> GetMemberAsync(int memberId)
    {
        var members = await GetJsonArrayAsync("/api/members");
        return Assert.Single(
            members,
            member => member.GetProperty("MemberId").GetInt32() == memberId);
    }

    private async Task<List<JsonElement>> GetLoansAsync(int memberId)
    {
        return await GetJsonArrayAsync($"/api/loans?memberId={memberId}");
    }

    private async Task<JsonElement> GetLoanAsync(int memberId, int loanId)
    {
        var loans = await GetLoansAsync(memberId);
        return Assert.Single(
            loans,
            loan => loan.GetProperty("LoanId").GetInt32() == loanId);
    }

    private async Task<JsonElement> GetJsonAsync(string url)
    {
        using var response = await Client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadJsonAsync(response);
    }

    private async Task<List<JsonElement>> GetJsonArrayAsync(string url)
    {
        var root = await GetJsonAsync(url);
        return root
            .EnumerateArray()
            .Select(element => element.Clone())
            .ToList();
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static async Task AssertErrorAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedMessage)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(expectedMessage, body.GetProperty("error").GetString());
        Assert.False(body.TryGetProperty("Error", out _));
    }

    private async Task<int> CreateMemberAsync(bool isActive = true)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var member = new Member
        {
            FullName = $"Test Member {suffix}",
            Email = $"{suffix}@test.local",
            IsActive = isActive,
            JoinedAt = DateTime.UtcNow
        };

        await using var scope = _fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        db.Members.Add(member);
        await db.SaveChangesAsync();

        return member.MemberId;
    }

    private async Task<int> CreateBookAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];
        var book = new Book
        {
            Title = $"Test Book {suffix}",
            Author = "Test Author",
            Isbn = $"TEST-{suffix}",
            IsAvailable = true
        };

        await using var scope = _fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        db.Books.Add(book);
        await db.SaveChangesAsync();

        return book.BookId;
    }

    private async Task MoveLoanIntoPastAsync(int loanId, int daysLate)
    {
        var today = DateTime.UtcNow.Date;

        await using var scope = _fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        var loan = await db.Loans.SingleAsync(candidate => candidate.LoanId == loanId);

        loan.DueAt = today.AddDays(-daysLate).AddHours(12);
        loan.BorrowedAt = loan.DueAt.AddDays(-14);

        await db.SaveChangesAsync();
    }
}
