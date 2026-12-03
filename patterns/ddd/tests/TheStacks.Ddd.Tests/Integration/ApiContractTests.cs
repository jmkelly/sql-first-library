using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TheStacks.Ddd.Tests.Integration;

[Collection("ddd-api")]
public sealed class ApiContractTests(DddApiFixture fixture)
{
    private HttpClient Client => fixture.Client;

    [Fact]
    public async Task BorrowHappyPath_ReturnsCreatedLoanAndMakesBookUnavailable()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();

        using var response = await Api.BorrowAsync(Client, memberId, bookId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var loan = await Api.ReadJsonAsync(response);
        var loanId = loan.GetProperty("LoanId").GetInt32();
        Assert.True(loanId > 0);
        Assert.Equal(memberId, loan.GetProperty("MemberId").GetInt32());
        Assert.Equal(bookId, loan.GetProperty("BookId").GetInt32());
        Assert.InRange(
            loan.GetProperty("DueAt").GetDateTime(),
            DateTime.UtcNow.AddDays(13),
            DateTime.UtcNow.AddDays(15));

        var book = await Api.FindBookAsync(Client, bookId);
        Assert.False(book.GetProperty("IsAvailable").GetBoolean());

        var listed = await Api.FindLoanAsync(Client, memberId, loanId);
        Assert.Equal(0m, listed.GetProperty("FineAmount").GetDecimal());
        Assert.False(listed.GetProperty("FinePaid").GetBoolean());
        Assert.Equal(0, listed.GetProperty("DaysOverdue").GetInt32());
        Assert.Equal(JsonValueKind.Null, listed.GetProperty("ReturnedAt").ValueKind);
    }

    [Fact]
    public async Task BorrowingTheSameBookTwice_ReturnsBadRequest()
    {
        var firstMemberId = await fixture.CreateMemberAsync();
        var secondMemberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();

        await Api.BorrowAndGetIdAsync(Client, firstMemberId, bookId);

        using var response = await Api.BorrowAsync(Client, secondMemberId, bookId);

        await Api.AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "Book is already on loan.");
    }

    [Fact]
    public async Task InactiveMember_ReturnsBadRequest()
    {
        var memberId = await fixture.CreateMemberAsync(isActive: false);
        var bookId = await fixture.CreateBookAsync();

        using var response = await Api.BorrowAsync(Client, memberId, bookId);

        await Api.AssertErrorAsync(response, HttpStatusCode.BadRequest, "Member is inactive.");
    }

    [Fact]
    public async Task FourthActiveLoan_ReturnsBadRequest()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookIds = new List<int>();

        for (var index = 0; index < 4; index++)
        {
            bookIds.Add(await fixture.CreateBookAsync());
        }

        for (var index = 0; index < 3; index++)
        {
            await Api.BorrowAndGetIdAsync(Client, memberId, bookIds[index]);
        }

        using var response = await Api.BorrowAsync(Client, memberId, bookIds[3]);

        await Api.AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "Member has reached the active loan limit.");
    }

    [Fact]
    public async Task OverdueReturn_AssessesDaysLateAndFine()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();
        var loanId = await Api.BorrowAndGetIdAsync(Client, memberId, bookId);

        await fixture.MoveLoanIntoPastAsync(loanId, daysLate: 5);

        using var response = await Client.PostAsync($"/api/loans/{loanId}/return", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Api.ReadJsonAsync(response);
        Assert.Equal(loanId, body.GetProperty("LoanId").GetInt32());
        Assert.Equal(5, body.GetProperty("DaysLate").GetInt32());
        Assert.Equal(2.50m, body.GetProperty("FineAmount").GetDecimal());
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("ReturnedAt").ValueKind);

        var loan = await Api.FindLoanAsync(Client, memberId, loanId);
        Assert.Equal(2.50m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.False(loan.GetProperty("FinePaid").GetBoolean());
        Assert.Equal(0, loan.GetProperty("DaysOverdue").GetInt32());

        var member = await Api.FindMemberAsync(Client, memberId);
        Assert.Equal(2.50m, member.GetProperty("OutstandingFines").GetDecimal());
        Assert.Equal(0, member.GetProperty("ActiveLoans").GetInt32());

        var book = await Api.FindBookAsync(Client, bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());

        using var secondReturn = await Client.PostAsync($"/api/loans/{loanId}/return", null);
        await Api.AssertErrorAsync(
            secondReturn,
            HttpStatusCode.BadRequest,
            "Loan has already been returned.");
    }

    [Fact]
    public async Task OnTimeReturn_HasZeroFineAndIsRecordedPaid()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();
        var loanId = await Api.BorrowAndGetIdAsync(Client, memberId, bookId);

        using var response = await Client.PostAsync($"/api/loans/{loanId}/return", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Api.ReadJsonAsync(response);
        Assert.Equal(0, body.GetProperty("DaysLate").GetInt32());
        Assert.Equal(0m, body.GetProperty("FineAmount").GetDecimal());

        var loan = await Api.FindLoanAsync(Client, memberId, loanId);
        Assert.Equal(0m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.True(loan.GetProperty("FinePaid").GetBoolean());

        var member = await Api.FindMemberAsync(Client, memberId);
        Assert.Equal(0m, member.GetProperty("OutstandingFines").GetDecimal());

        var book = await Api.FindBookAsync(Client, bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task UnpaidFine_BlocksBorrowing_AndPayingClearsIt()
    {
        var memberId = await fixture.CreateMemberAsync();
        var firstBookId = await fixture.CreateBookAsync();
        var secondBookId = await fixture.CreateBookAsync();

        var loanId = await Api.BorrowAndGetIdAsync(Client, memberId, firstBookId);
        await fixture.MoveLoanIntoPastAsync(loanId, daysLate: 3);

        using (var returned = await Client.PostAsync($"/api/loans/{loanId}/return", null))
        {
            Assert.Equal(HttpStatusCode.OK, returned.StatusCode);
            var body = await Api.ReadJsonAsync(returned);
            Assert.Equal(1.50m, body.GetProperty("FineAmount").GetDecimal());
        }

        using (var blocked = await Api.BorrowAsync(Client, memberId, secondBookId))
        {
            await Api.AssertErrorAsync(
                blocked,
                HttpStatusCode.BadRequest,
                "Member has unpaid fines.");
        }

        using (var paid = await Client.PostAsync($"/api/members/{memberId}/pay-fines", null))
        {
            Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
            var body = await Api.ReadJsonAsync(paid);
            Assert.Equal(memberId, body.GetProperty("MemberId").GetInt32());
            Assert.Equal(1.50m, body.GetProperty("AmountPaid").GetDecimal());
        }

        var member = await Api.FindMemberAsync(Client, memberId);
        Assert.Equal(0m, member.GetProperty("OutstandingFines").GetDecimal());

        var loan = await Api.FindLoanAsync(Client, memberId, loanId);
        Assert.True(loan.GetProperty("FinePaid").GetBoolean());

        await Api.BorrowAndGetIdAsync(Client, memberId, secondBookId);
    }

    [Fact]
    public async Task UnknownMemberBookAndLoan_ReturnNotFound()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();

        using (var response = await Api.BorrowAsync(Client, 999_999, bookId))
        {
            await Api.AssertErrorAsync(response, HttpStatusCode.NotFound, "Member not found.");
        }

        using (var response = await Api.BorrowAsync(Client, memberId, 999_999))
        {
            await Api.AssertErrorAsync(response, HttpStatusCode.NotFound, "Book not found.");
        }

        using (var response = await Client.PostAsync("/api/loans/999999/return", null))
        {
            await Api.AssertErrorAsync(response, HttpStatusCode.NotFound, "Loan not found.");
        }

        using (var response = await Client.PostAsync("/api/members/999999/pay-fines", null))
        {
            await Api.AssertErrorAsync(response, HttpStatusCode.NotFound, "Member not found.");
        }
    }

    [Fact]
    public async Task GetLoans_FiltersByMemberAndReturnsEmptyArrayForNewMember()
    {
        var firstMemberId = await fixture.CreateMemberAsync();
        var secondMemberId = await fixture.CreateMemberAsync();
        var memberWithoutLoansId = await fixture.CreateMemberAsync();
        var firstBookId = await fixture.CreateBookAsync();
        var secondBookId = await fixture.CreateBookAsync();

        var firstLoanId = await Api.BorrowAndGetIdAsync(Client, firstMemberId, firstBookId);
        var secondLoanId = await Api.BorrowAndGetIdAsync(Client, secondMemberId, secondBookId);

        var firstMemberLoans = await Api.GetArrayAsync(Client, $"/api/loans?memberId={firstMemberId}");
        var onlyLoan = Assert.Single(firstMemberLoans);
        Assert.Equal(firstLoanId, onlyLoan.GetProperty("LoanId").GetInt32());

        var empty = await Api.GetArrayAsync(Client, $"/api/loans?memberId={memberWithoutLoansId}");
        Assert.Empty(empty);

        var allLoans = await Api.GetArrayAsync(Client, "/api/loans");
        Assert.Contains(allLoans, loan => loan.GetProperty("LoanId").GetInt32() == firstLoanId);
        Assert.Contains(allLoans, loan => loan.GetProperty("LoanId").GetInt32() == secondLoanId);
    }

    [Fact]
    public async Task SuccessJson_UsesPascalCasePropertyNames()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();

        var book = await Api.FindBookAsync(Client, bookId);
        Assert.True(book.TryGetProperty("BookId", out _));
        Assert.True(book.TryGetProperty("Title", out _));
        Assert.True(book.TryGetProperty("Author", out _));
        Assert.True(book.TryGetProperty("Isbn", out _));
        Assert.True(book.TryGetProperty("IsAvailable", out _));
        Assert.False(book.TryGetProperty("bookId", out _));

        var member = await Api.FindMemberAsync(Client, memberId);
        Assert.True(member.TryGetProperty("MemberId", out _));
        Assert.True(member.TryGetProperty("FullName", out _));
        Assert.True(member.TryGetProperty("OutstandingFines", out _));
        Assert.True(member.TryGetProperty("ActiveLoans", out _));
        Assert.False(member.TryGetProperty("memberId", out _));

        using var response = await Api.BorrowAsync(Client, memberId, bookId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var receipt = await Api.ReadJsonAsync(response);
        Assert.True(receipt.TryGetProperty("LoanId", out _));
        Assert.True(receipt.TryGetProperty("MemberId", out _));
        Assert.True(receipt.TryGetProperty("BookId", out _));
        Assert.True(receipt.TryGetProperty("DueAt", out _));
        Assert.False(receipt.TryGetProperty("loanId", out _));
    }

    [Fact]
    public async Task MalformedJsonBody_ReturnsBadRequest()
    {
        using var content = Api.MalformedJson();
        using var response = await Client.PostAsync("/api/loans", content);

        await Api.AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "Invalid request body.");
    }

    [Fact]
    public async Task MetadataEndpoints_DescribeThePattern()
    {
        var health = await Api.GetJsonAsync(Client, "/api/health");
        Assert.Equal("ok", health.GetProperty("status").GetString());
        Assert.Equal("StacksDdd", health.GetProperty("database").GetString());
        Assert.Equal("ddd", health.GetProperty("pattern").GetString());

        var meta = await Api.GetJsonAsync(Client, "/api/meta");
        Assert.Equal("ddd", meta.GetProperty("slug").GetString());
        Assert.Equal("Tactical DDD", meta.GetProperty("name").GetString());
        Assert.Equal("Rich domain", meta.GetProperty("family").GetString());
        Assert.Equal(5087, meta.GetProperty("port").GetInt32());
        Assert.Equal("StacksDdd", meta.GetProperty("database").GetString());
        Assert.Equal("patterns/ddd", meta.GetProperty("source").GetString());

        var root = await Api.GetJsonAsync(Client, "/");
        Assert.Equal("ddd", root.GetProperty("pattern").GetString());
        Assert.Equal("http://localhost:5080/?pattern=ddd", root.GetProperty("hub").GetString());
    }

    [Fact]
    public async Task ConcurrentBorrowsOfTheSameBook_OnlyOneSucceeds()
    {
        var firstMemberId = await fixture.CreateMemberAsync();
        var secondMemberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();

        var responses = await Task.WhenAll(
            Api.BorrowAsync(Client, firstMemberId, bookId),
            Api.BorrowAsync(Client, secondMemberId, bookId));

        try
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
            var rejected = Assert.Single(
                responses,
                response => response.StatusCode == HttpStatusCode.BadRequest);
            await Api.AssertErrorAsync(
                rejected,
                HttpStatusCode.BadRequest,
                "Book is already on loan.");
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }

        var allLoans = await Api.GetArrayAsync(Client, "/api/loans");
        var activeForBook = allLoans
            .Where(loan => loan.GetProperty("BookId").GetInt32() == bookId)
            .Where(loan => loan.GetProperty("ReturnedAt").ValueKind == JsonValueKind.Null)
            .ToArray();

        Assert.Single(activeForBook);
    }
}
