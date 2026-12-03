using System.Net;
using System.Text;
using System.Text.Json;
using TheStacks.Cqrs.Infrastructure.Bootstrap;

namespace TheStacks.Cqrs.Tests;

[Collection("cqrs-database")]
public sealed class ApiTests(CqrsFixture fixture)
{
    private HttpClient Client => fixture.Client;

    [Fact]
    public async Task BorrowHappyPath_Returns201ShapeAndMarksBookUnavailable()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();

        var response = await Client.BorrowAsync(memberId, bookId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.ReadJsonAsync();
        var loanId = body.GetProperty("LoanId").GetInt32();
        Assert.True(loanId > 0);
        Assert.Equal(memberId, body.GetProperty("MemberId").GetInt32());
        Assert.Equal(bookId, body.GetProperty("BookId").GetInt32());
        Assert.InRange(
            body.GetProperty("DueAt").GetDateTime(),
            DateTime.UtcNow.AddDays(13.9),
            DateTime.UtcNow.AddDays(14.1));

        var book = await GetBookAsync(bookId);
        Assert.False(book.GetProperty("IsAvailable").GetBoolean());

        var loan = await GetLoanAsync(loanId);
        Assert.Equal(memberId, loan.GetProperty("MemberId").GetInt32());
        Assert.Equal(bookId, loan.GetProperty("BookId").GetInt32());
        Assert.Equal(JsonValueKind.Null, loan.GetProperty("ReturnedAt").ValueKind);
        Assert.Equal(0, loan.GetProperty("DaysOverdue").GetInt32());
    }

    [Fact]
    public async Task SecondBorrowOfSameBook_Returns400BookAlreadyOnLoan()
    {
        var firstMemberId = await fixture.CreateMemberAsync();
        var secondMemberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();

        await BorrowAsync(firstMemberId, bookId);

        var response = await Client.BorrowAsync(secondMemberId, bookId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Book is already on loan.", await response.ReadErrorAsync());
    }

    [Fact]
    public async Task InactiveMember_Returns400MemberIsInactive()
    {
        var memberId = await fixture.CreateMemberAsync(isActive: false);
        var bookId = await fixture.CreateBookAsync();

        var response = await Client.BorrowAsync(memberId, bookId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Member is inactive.", await response.ReadErrorAsync());
    }

    [Fact]
    public async Task FourthActiveLoan_Returns400ActiveLoanLimit()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookIds = new List<int>();
        for (var index = 0; index < 4; index++)
        {
            bookIds.Add(await fixture.CreateBookAsync());
        }

        await BorrowAsync(memberId, bookIds[0]);
        await BorrowAsync(memberId, bookIds[1]);
        await BorrowAsync(memberId, bookIds[2]);

        var response = await Client.BorrowAsync(memberId, bookIds[3]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "Member has reached the active loan limit.",
            await response.ReadErrorAsync());
    }

    [Fact]
    public async Task OverdueReturn_ComputesDaysLateAndFine()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();
        var loanId = await BorrowAsync(memberId, bookId);

        await fixture.MoveLoanIntoPastAsync(loanId, daysLate: 5);

        var activeLoan = await GetLoanAsync(loanId);
        Assert.Equal(5, activeLoan.GetProperty("DaysOverdue").GetInt32());

        var response = await Client.PostAsync($"/api/loans/{loanId}/return", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal(loanId, body.GetProperty("LoanId").GetInt32());
        Assert.Equal(5, body.GetProperty("DaysLate").GetInt32());
        Assert.Equal(2.50m, body.GetProperty("FineAmount").GetDecimal());
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("ReturnedAt").ValueKind);

        var loan = await GetLoanAsync(loanId);
        Assert.Equal(2.50m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.False(loan.GetProperty("FinePaid").GetBoolean());
        Assert.Equal(0, loan.GetProperty("DaysOverdue").GetInt32());

        var member = await GetMemberAsync(memberId);
        Assert.Equal(2.50m, member.GetProperty("OutstandingFines").GetDecimal());
        Assert.Equal(0, member.GetProperty("ActiveLoans").GetInt32());

        var book = await GetBookAsync(bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task OnTimeReturn_RecordsZeroFineAsPaid()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();
        var loanId = await BorrowAsync(memberId, bookId);

        var response = await Client.PostAsync($"/api/loans/{loanId}/return", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal(0, body.GetProperty("DaysLate").GetInt32());
        Assert.Equal(0m, body.GetProperty("FineAmount").GetDecimal());

        var loan = await GetLoanAsync(loanId);
        Assert.Equal(0m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.True(loan.GetProperty("FinePaid").GetBoolean());

        var book = await GetBookAsync(bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task UnpaidFineBlocksBorrowing_AndPayingClearsIt()
    {
        var memberId = await fixture.CreateMemberAsync();
        var firstBookId = await fixture.CreateBookAsync();
        var secondBookId = await fixture.CreateBookAsync();

        var loanId = await BorrowAsync(memberId, firstBookId);
        await fixture.MoveLoanIntoPastAsync(loanId, daysLate: 3);

        var returned = await Client.PostAsync($"/api/loans/{loanId}/return", content: null);
        Assert.Equal(HttpStatusCode.OK, returned.StatusCode);
        Assert.Equal(1.50m, (await returned.ReadJsonAsync()).GetProperty("FineAmount").GetDecimal());

        var blocked = await Client.BorrowAsync(memberId, secondBookId);
        Assert.Equal(HttpStatusCode.BadRequest, blocked.StatusCode);
        Assert.Equal("Member has unpaid fines.", await blocked.ReadErrorAsync());

        var paid = await Client.PostAsync($"/api/members/{memberId}/pay-fines", content: null);
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        var paidBody = await paid.ReadJsonAsync();
        Assert.Equal(memberId, paidBody.GetProperty("MemberId").GetInt32());
        Assert.Equal(1.50m, paidBody.GetProperty("AmountPaid").GetDecimal());

        var member = await GetMemberAsync(memberId);
        Assert.Equal(0m, member.GetProperty("OutstandingFines").GetDecimal());

        var settledLoan = await GetLoanAsync(loanId);
        Assert.True(settledLoan.GetProperty("FinePaid").GetBoolean());

        var success = await Client.BorrowAsync(memberId, secondBookId);
        Assert.Equal(HttpStatusCode.Created, success.StatusCode);
    }

    [Fact]
    public async Task PayFines_WithNoOutstandingFine_ReturnsZero()
    {
        var memberId = await fixture.CreateMemberAsync();

        var response = await Client.PostAsync($"/api/members/{memberId}/pay-fines", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0m, (await response.ReadJsonAsync()).GetProperty("AmountPaid").GetDecimal());
    }

    [Fact]
    public async Task UnknownMember_Returns404MemberNotFound()
    {
        var bookId = await fixture.CreateBookAsync();

        var response = await Client.BorrowAsync(int.MaxValue, bookId);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Member not found.", await response.ReadErrorAsync());
    }

    [Fact]
    public async Task UnknownBook_Returns404BookNotFound()
    {
        var memberId = await fixture.CreateMemberAsync();

        var response = await Client.BorrowAsync(memberId, int.MaxValue);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Book not found.", await response.ReadErrorAsync());
    }

    [Fact]
    public async Task UnknownLoan_Returns404LoanNotFound()
    {
        var response = await Client.PostAsync($"/api/loans/{int.MaxValue}/return", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Loan not found.", await response.ReadErrorAsync());
    }

    [Fact]
    public async Task UnknownMemberPayFines_Returns404MemberNotFound()
    {
        var response = await Client.PostAsync(
            $"/api/members/{int.MaxValue}/pay-fines",
            content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Member not found.", await response.ReadErrorAsync());
    }

    [Fact]
    public async Task GetLoans_FiltersByMember_AndReturnsEmptyArray()
    {
        var firstMemberId = await fixture.CreateMemberAsync();
        var secondMemberId = await fixture.CreateMemberAsync();
        var firstBookId = await fixture.CreateBookAsync();
        var secondBookId = await fixture.CreateBookAsync();
        var firstLoanId = await BorrowAsync(firstMemberId, firstBookId);
        var secondLoanId = await BorrowAsync(secondMemberId, secondBookId);

        var firstResponse = await Client.GetAsync($"/api/loans?memberId={firstMemberId}");
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        var firstLoans = await firstResponse.ReadArrayAsync();
        var onlyLoan = Assert.Single(firstLoans);
        Assert.Equal(firstLoanId, onlyLoan.GetProperty("LoanId").GetInt32());

        var secondResponse = await Client.GetAsync($"/api/loans?memberId={secondMemberId}");
        var secondLoans = await secondResponse.ReadArrayAsync();
        Assert.Contains(
            secondLoans,
            loan => loan.GetProperty("LoanId").GetInt32() == secondLoanId);

        var emptyMemberId = await fixture.CreateMemberAsync();
        var emptyResponse = await Client.GetAsync($"/api/loans?memberId={emptyMemberId}");
        Assert.Equal(HttpStatusCode.OK, emptyResponse.StatusCode);
        Assert.Empty(await emptyResponse.ReadArrayAsync());
    }

    [Fact]
    public async Task SuccessJson_UsesPascalCasePropertyNames()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();
        var loanId = await BorrowAsync(memberId, bookId);

        var book = await GetBookAsync(bookId);
        Assert.True(book.TryGetProperty("BookId", out _));
        Assert.True(book.TryGetProperty("Title", out _));
        Assert.True(book.TryGetProperty("Author", out _));
        Assert.True(book.TryGetProperty("Isbn", out _));
        Assert.True(book.TryGetProperty("IsAvailable", out _));
        Assert.False(book.TryGetProperty("bookId", out _));

        var member = await GetMemberAsync(memberId);
        Assert.True(member.TryGetProperty("MemberId", out _));
        Assert.True(member.TryGetProperty("FullName", out _));
        Assert.True(member.TryGetProperty("Email", out _));
        Assert.True(member.TryGetProperty("IsActive", out _));
        Assert.True(member.TryGetProperty("JoinedAt", out _));
        Assert.True(member.TryGetProperty("ActiveLoans", out _));
        Assert.True(member.TryGetProperty("OutstandingFines", out _));
        Assert.False(member.TryGetProperty("memberId", out _));

        var loan = await GetLoanAsync(loanId);
        Assert.True(loan.TryGetProperty("LoanId", out _));
        Assert.True(loan.TryGetProperty("MemberId", out _));
        Assert.True(loan.TryGetProperty("MemberName", out _));
        Assert.True(loan.TryGetProperty("BookId", out _));
        Assert.True(loan.TryGetProperty("BookTitle", out _));
        Assert.True(loan.TryGetProperty("BorrowedAt", out _));
        Assert.True(loan.TryGetProperty("DueAt", out _));
        Assert.True(loan.TryGetProperty("ReturnedAt", out _));
        Assert.True(loan.TryGetProperty("FineAmount", out _));
        Assert.True(loan.TryGetProperty("FinePaid", out _));
        Assert.True(loan.TryGetProperty("DaysOverdue", out _));
        Assert.False(loan.TryGetProperty("loanId", out _));
    }

    [Fact]
    public async Task MalformedJson_Returns400InvalidRequestBody()
    {
        using var content = new StringContent(
            "{\"memberId\":",
            Encoding.UTF8,
            "application/json");

        var response = await Client.PostAsync("/api/loans", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Invalid request body.", await response.ReadErrorAsync());
    }

    [Fact]
    public async Task DoubleBorrow_Concurrency_AllowsExactlyOneActiveLoan()
    {
        var firstMemberId = await fixture.CreateMemberAsync();
        var secondMemberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();

        var responses = await Task.WhenAll(
            Client.BorrowAsync(firstMemberId, bookId),
            Client.BorrowAsync(secondMemberId, bookId));

        var statuses = responses
            .Select(response => (int)response.StatusCode)
            .OrderBy(status => status)
            .ToArray();

        Assert.Equal([201, 400], statuses);

        var rejected = responses.Single(
            response => response.StatusCode == HttpStatusCode.BadRequest);
        Assert.Equal("Book is already on loan.", await rejected.ReadErrorAsync());

        Assert.Equal(1, await fixture.GetActiveLoanCountAsync(bookId));
    }

    [Fact]
    public async Task MetadataAndHealth_DescribeThePatternAndDatabase()
    {
        var root = await Client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, root.StatusCode);
        var rootBody = await root.ReadJsonAsync();
        Assert.Equal("cqrs", rootBody.GetProperty("pattern").GetString());
        Assert.Equal("http://localhost:5080/?pattern=cqrs", rootBody.GetProperty("hub").GetString());

        var meta = await Client.GetAsync("/api/meta");
        var metaBody = await meta.ReadJsonAsync();
        Assert.Equal("cqrs", metaBody.GetProperty("slug").GetString());
        Assert.Equal("CQRS", metaBody.GetProperty("name").GetString());
        Assert.Equal(5088, metaBody.GetProperty("port").GetInt32());
        Assert.Equal(
            DatabaseBootstrapper.LogicalDatabaseName,
            metaBody.GetProperty("database").GetString());
        Assert.Equal("patterns/cqrs", metaBody.GetProperty("source").GetString());

        var health = await Client.GetAsync("/api/health");
        var healthBody = await health.ReadJsonAsync();
        Assert.Equal("ok", healthBody.GetProperty("status").GetString());
        Assert.Equal(
            DatabaseBootstrapper.LogicalDatabaseName,
            healthBody.GetProperty("database").GetString());
        Assert.Equal("cqrs", healthBody.GetProperty("pattern").GetString());
    }

    private async Task<int> BorrowAsync(int memberId, int bookId)
    {
        var response = await Client.BorrowAsync(memberId, bookId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("LoanId").GetInt32();
    }

    private async Task<JsonElement> GetBookAsync(int bookId)
    {
        var response = await Client.GetAsync("/api/books");
        response.EnsureSuccessStatusCode();
        var books = await response.ReadArrayAsync();
        return Assert.Single(books, book => book.GetProperty("BookId").GetInt32() == bookId);
    }

    private async Task<JsonElement> GetMemberAsync(int memberId)
    {
        var response = await Client.GetAsync("/api/members");
        response.EnsureSuccessStatusCode();
        var members = await response.ReadArrayAsync();
        return Assert.Single(members, member => member.GetProperty("MemberId").GetInt32() == memberId);
    }

    private async Task<JsonElement> GetLoanAsync(int loanId)
    {
        var response = await Client.GetAsync("/api/loans");
        response.EnsureSuccessStatusCode();
        var loans = await response.ReadArrayAsync();
        return Assert.Single(loans, loan => loan.GetProperty("LoanId").GetInt32() == loanId);
    }
}
