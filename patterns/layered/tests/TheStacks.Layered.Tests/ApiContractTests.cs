using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace TheStacks.Layered.Tests;

[Collection("database")]
public sealed class ApiContractTests
{
    private readonly SqliteFixture _fixture;

    public ApiContractTests(SqliteFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Root_ReturnsPatternAndHubLink()
    {
        var response = await _fixture.Client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await HttpJson.ReadAsync(response);
        Assert.Equal("layered", json.GetProperty("pattern").GetString());
        Assert.Equal(
            "http://localhost:5080/?pattern=layered",
            json.GetProperty("hub").GetString());
    }

    [Fact]
    public async Task Health_ReturnsStatusDatabaseAndPattern()
    {
        var response = await _fixture.Client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await HttpJson.ReadAsync(response);
        Assert.Equal("ok", json.GetProperty("status").GetString());
        Assert.Equal("StacksLayered", json.GetProperty("database").GetString());
        Assert.Equal("layered", json.GetProperty("pattern").GetString());
    }

    [Fact]
    public async Task Meta_ReturnsLayeredMetadata()
    {
        var response = await _fixture.Client.GetAsync("/api/meta");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await HttpJson.ReadAsync(response);
        Assert.Equal("layered", json.GetProperty("slug").GetString());
        Assert.Equal("Layered", json.GetProperty("name").GetString());
        Assert.Equal("N-tier", json.GetProperty("family").GetString());
        Assert.Equal(5084, json.GetProperty("port").GetInt32());
        Assert.Equal("StacksLayered", json.GetProperty("database").GetString());
        Assert.Equal("patterns/layered", json.GetProperty("source").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("tagline").GetString()));
    }

    [Fact]
    public async Task Books_AreOrderedByTitle_AndUsePascalCase()
    {
        var response = await _fixture.Client.GetAsync("/api/books");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await HttpJson.ReadAsync(response);
        var books = json.EnumerateArray().ToArray();
        Assert.NotEmpty(books);

        var titles = books
            .Select(book => book.GetProperty("Title").GetString()!)
            .ToArray();

        Assert.Equal(
            titles.OrderBy(title => title, StringComparer.OrdinalIgnoreCase),
            titles);

        var first = books[0];
        Assert.True(first.TryGetProperty("BookId", out var bookId));
        Assert.Equal(JsonValueKind.Number, bookId.ValueKind);
        Assert.True(first.TryGetProperty("Title", out _));
        Assert.True(first.TryGetProperty("Author", out _));
        Assert.True(first.TryGetProperty("Isbn", out _));
        Assert.True(first.TryGetProperty("IsAvailable", out var available));
        Assert.Equal(JsonValueKind.True, available.ValueKind);
        Assert.False(first.TryGetProperty("bookId", out _));

        Assert.Contains(
            books,
            book => book.GetProperty("Isbn").GetString() == "978-0201616224");
    }

    [Fact]
    public async Task Members_AreOrderedByFullName_AndUsePascalCase()
    {
        var response = await _fixture.Client.GetAsync("/api/members");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await HttpJson.ReadAsync(response);
        var members = json.EnumerateArray().ToArray();
        Assert.NotEmpty(members);

        var names = members
            .Select(member => member.GetProperty("FullName").GetString()!)
            .ToArray();

        Assert.Equal(
            names.OrderBy(name => name, StringComparer.OrdinalIgnoreCase),
            names);

        var emails = members
            .Select(member => member.GetProperty("Email").GetString())
            .ToHashSet();

        Assert.Contains("ada@example.com", emails);
        Assert.Contains("grace@example.com", emails);
        Assert.Contains("alan@example.com", emails);

        var first = members[0];
        Assert.True(first.TryGetProperty("MemberId", out _));
        Assert.True(first.TryGetProperty("FullName", out _));
        Assert.True(first.TryGetProperty("Email", out _));
        Assert.True(first.TryGetProperty("IsActive", out _));
        Assert.True(first.TryGetProperty("JoinedAt", out var joinedAt));
        Assert.EndsWith("Z", joinedAt.GetString());
        Assert.True(first.TryGetProperty("ActiveLoans", out _));
        Assert.True(first.TryGetProperty("OutstandingFines", out _));
        Assert.False(first.TryGetProperty("memberId", out _));
    }

    [Fact]
    public async Task BorrowHappyPath_Returns201AndMarksBookUnavailable()
    {
        var memberId = await TestData.CreateMemberAsync(_fixture);
        var bookId = await TestData.CreateBookAsync(_fixture);

        var response = await _fixture.Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId, bookId });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var json = await HttpJson.ReadAsync(response);
        var loanId = json.GetProperty("LoanId").GetInt32();

        Assert.True(loanId > 0);
        Assert.Equal(memberId, json.GetProperty("MemberId").GetInt32());
        Assert.Equal(bookId, json.GetProperty("BookId").GetInt32());
        Assert.InRange(
            json.GetProperty("DueAt").GetDateTime(),
            DateTime.UtcNow.AddDays(13.9),
            DateTime.UtcNow.AddDays(14.1));

        var names = json.EnumerateObject().Select(property => property.Name).ToArray();
        Assert.Equal(4, names.Length);
        Assert.Contains("LoanId", names);
        Assert.Contains("MemberId", names);
        Assert.Contains("BookId", names);
        Assert.Contains("DueAt", names);

        var book = await TestData.GetBookAsync(_fixture, bookId);
        Assert.False(book.IsAvailable);

        var loan = await TestData.GetLoanAsync(_fixture, loanId);
        Assert.Equal(memberId, loan.MemberId);
        Assert.Equal(bookId, loan.BookId);
        Assert.Null(loan.ReturnedAt);
        Assert.Equal(0m, loan.FineAmount);
    }

    [Fact]
    public async Task SecondBorrowOfSameBook_Returns400()
    {
        var firstMemberId = await TestData.CreateMemberAsync(_fixture);
        var secondMemberId = await TestData.CreateMemberAsync(_fixture);
        var bookId = await TestData.CreateBookAsync(_fixture);

        var first = await _fixture.Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId = firstMemberId, bookId });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await _fixture.Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId = secondMemberId, bookId });

        await HttpJson.AssertErrorAsync(
            second,
            HttpStatusCode.BadRequest,
            "Book is already on loan.");
    }

    [Fact]
    public async Task InactiveMember_Returns400()
    {
        var memberId = await TestData.CreateMemberAsync(_fixture, isActive: false);
        var bookId = await TestData.CreateBookAsync(_fixture);

        var response = await _fixture.Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId, bookId });

        await HttpJson.AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "Member is inactive.");
    }

    [Fact]
    public async Task FourthActiveLoan_Returns400()
    {
        var memberId = await TestData.CreateMemberAsync(_fixture);
        var bookIds = new List<int>();
        for (var index = 0; index < 4; index++)
        {
            bookIds.Add(await TestData.CreateBookAsync(_fixture));
        }

        foreach (var bookId in bookIds.Take(3))
        {
            var response = await _fixture.Client.PostAsJsonAsync(
                "/api/loans",
                new { memberId, bookId });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        var fourth = await _fixture.Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId, bookId = bookIds[3] });

        await HttpJson.AssertErrorAsync(
            fourth,
            HttpStatusCode.BadRequest,
            "Member has reached the active loan limit.");
    }

    [Fact]
    public async Task OverdueReturn_ReturnsDaysLateAndFine()
    {
        var memberId = await TestData.CreateMemberAsync(_fixture);
        var bookId = await TestData.CreateBookAsync(_fixture);
        var loanId = await BorrowAsync(memberId, bookId);

        await TestData.MoveLoanIntoPastAsync(_fixture, loanId, daysLate: 5);

        var response = await _fixture.Client.PostAsync(
            $"/api/loans/{loanId}/return",
            content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await HttpJson.ReadAsync(response);
        Assert.Equal(loanId, json.GetProperty("LoanId").GetInt32());
        Assert.Equal(5, json.GetProperty("DaysLate").GetInt32());
        Assert.Equal(2.50m, json.GetProperty("FineAmount").GetDecimal());
        Assert.True(json.TryGetProperty("ReturnedAt", out var returnedAt));
        Assert.NotEqual(JsonValueKind.Null, returnedAt.ValueKind);

        var loan = await TestData.GetLoanAsync(_fixture, loanId);
        Assert.False(loan.FinePaid);
        Assert.Equal(2.50m, loan.FineAmount);

        var book = await TestData.GetBookAsync(_fixture, bookId);
        Assert.True(book.IsAvailable);

        var members = await HttpJson.ReadAsync(
            await _fixture.Client.GetAsync("/api/members"));
        var member = Assert.Single(
            members.EnumerateArray(),
            item => item.GetProperty("MemberId").GetInt32() == memberId);
        Assert.Equal(2.50m, member.GetProperty("OutstandingFines").GetDecimal());
    }

    [Fact]
    public async Task OnTimeReturn_ReturnsZeroFineAndMarksPaid()
    {
        var memberId = await TestData.CreateMemberAsync(_fixture);
        var bookId = await TestData.CreateBookAsync(_fixture);
        var loanId = await BorrowAsync(memberId, bookId);

        var response = await _fixture.Client.PostAsync(
            $"/api/loans/{loanId}/return",
            content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await HttpJson.ReadAsync(response);
        Assert.Equal(0, json.GetProperty("DaysLate").GetInt32());
        Assert.Equal(0m, json.GetProperty("FineAmount").GetDecimal());

        var loan = await TestData.GetLoanAsync(_fixture, loanId);
        Assert.True(loan.FinePaid);
        Assert.Equal(0m, loan.FineAmount);
        Assert.NotNull(loan.ReturnedAt);

        var book = await TestData.GetBookAsync(_fixture, bookId);
        Assert.True(book.IsAvailable);
    }

    [Fact]
    public async Task UnpaidFineBlocksBorrowing_ThenPayingClearsIt()
    {
        var memberId = await TestData.CreateMemberAsync(_fixture);
        var firstBookId = await TestData.CreateBookAsync(_fixture);
        var secondBookId = await TestData.CreateBookAsync(_fixture);

        var loanId = await BorrowAsync(memberId, firstBookId);
        await TestData.MoveLoanIntoPastAsync(_fixture, loanId, daysLate: 3);

        var returned = await _fixture.Client.PostAsync(
            $"/api/loans/{loanId}/return",
            content: null);
        Assert.Equal(HttpStatusCode.OK, returned.StatusCode);

        var returnedJson = await HttpJson.ReadAsync(returned);
        Assert.Equal(1.50m, returnedJson.GetProperty("FineAmount").GetDecimal());

        var blocked = await _fixture.Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId, bookId = secondBookId });

        await HttpJson.AssertErrorAsync(
            blocked,
            HttpStatusCode.BadRequest,
            "Member has unpaid fines.");

        var paid = await _fixture.Client.PostAsync(
            $"/api/members/{memberId}/pay-fines",
            content: null);

        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);

        var paidJson = await HttpJson.ReadAsync(paid);
        Assert.Equal(memberId, paidJson.GetProperty("MemberId").GetInt32());
        Assert.Equal(1.50m, paidJson.GetProperty("AmountPaid").GetDecimal());

        var loan = await TestData.GetLoanAsync(_fixture, loanId);
        Assert.True(loan.FinePaid);

        var members = await HttpJson.ReadAsync(
            await _fixture.Client.GetAsync("/api/members"));
        var member = Assert.Single(
            members.EnumerateArray(),
            item => item.GetProperty("MemberId").GetInt32() == memberId);
        Assert.Equal(0m, member.GetProperty("OutstandingFines").GetDecimal());

        var success = await _fixture.Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId, bookId = secondBookId });

        Assert.Equal(HttpStatusCode.Created, success.StatusCode);
    }

    [Fact]
    public async Task UnknownMember_Returns404()
    {
        var bookId = await TestData.CreateBookAsync(_fixture);

        var response = await _fixture.Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId = int.MaxValue, bookId });

        await HttpJson.AssertErrorAsync(
            response,
            HttpStatusCode.NotFound,
            "Member not found.");
    }

    [Fact]
    public async Task UnknownBook_Returns404()
    {
        var memberId = await TestData.CreateMemberAsync(_fixture);

        var response = await _fixture.Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId, bookId = int.MaxValue });

        await HttpJson.AssertErrorAsync(
            response,
            HttpStatusCode.NotFound,
            "Book not found.");
    }

    [Fact]
    public async Task UnknownLoan_Returns404()
    {
        var response = await _fixture.Client.PostAsync(
            $"/api/loans/{int.MaxValue}/return",
            content: null);

        await HttpJson.AssertErrorAsync(
            response,
            HttpStatusCode.NotFound,
            "Loan not found.");
    }

    [Fact]
    public async Task UnknownMemberPayFines_Returns404()
    {
        var response = await _fixture.Client.PostAsync(
            $"/api/members/{int.MaxValue}/pay-fines",
            content: null);

        await HttpJson.AssertErrorAsync(
            response,
            HttpStatusCode.NotFound,
            "Member not found.");
    }

    [Fact]
    public async Task Loans_FilterByMember_AndEmptyForMemberWithoutLoans()
    {
        var firstMemberId = await TestData.CreateMemberAsync(_fixture);
        var secondMemberId = await TestData.CreateMemberAsync(_fixture);
        var emptyMemberId = await TestData.CreateMemberAsync(_fixture);
        var firstBookId = await TestData.CreateBookAsync(_fixture);
        var secondBookId = await TestData.CreateBookAsync(_fixture);

        var firstLoanId = await BorrowAsync(firstMemberId, firstBookId);
        var secondLoanId = await BorrowAsync(secondMemberId, secondBookId);

        var firstMemberLoans = await HttpJson.ReadAsync(
            await _fixture.Client.GetAsync($"/api/loans?memberId={firstMemberId}"));

        var firstLoan = Assert.Single(firstMemberLoans.EnumerateArray());
        Assert.Equal(firstLoanId, firstLoan.GetProperty("LoanId").GetInt32());

        var emptyLoans = await HttpJson.ReadAsync(
            await _fixture.Client.GetAsync($"/api/loans?memberId={emptyMemberId}"));
        Assert.Empty(emptyLoans.EnumerateArray());

        var allLoans = await HttpJson.ReadAsync(
            await _fixture.Client.GetAsync("/api/loans"));
        var all = allLoans.EnumerateArray().ToArray();

        Assert.Contains(all, loan => loan.GetProperty("LoanId").GetInt32() == firstLoanId);
        Assert.Contains(all, loan => loan.GetProperty("LoanId").GetInt32() == secondLoanId);
    }

    [Fact]
    public async Task LoanJson_UsesPascalCase()
    {
        var memberId = await TestData.CreateMemberAsync(_fixture);
        var bookId = await TestData.CreateBookAsync(_fixture);
        await BorrowAsync(memberId, bookId);

        var json = await HttpJson.ReadAsync(
            await _fixture.Client.GetAsync($"/api/loans?memberId={memberId}"));

        var loan = Assert.Single(json.EnumerateArray());
        var expected = new[]
        {
            "LoanId",
            "MemberId",
            "MemberName",
            "BookId",
            "BookTitle",
            "BorrowedAt",
            "DueAt",
            "ReturnedAt",
            "FineAmount",
            "FinePaid",
            "DaysOverdue"
        };

        foreach (var property in expected)
        {
            Assert.True(
                loan.TryGetProperty(property, out _),
                $"Expected PascalCase property {property}.");
        }

        Assert.False(loan.TryGetProperty("loanId", out _));
        Assert.Equal(JsonValueKind.Null, loan.GetProperty("ReturnedAt").ValueKind);
        Assert.Equal(0, loan.GetProperty("DaysOverdue").GetInt32());
    }

    [Fact]
    public async Task ActiveOverdueLoan_ReportsWholeDaysOverdue()
    {
        var memberId = await TestData.CreateMemberAsync(_fixture);
        var bookId = await TestData.CreateBookAsync(_fixture);
        var loanId = await BorrowAsync(memberId, bookId);

        await TestData.MoveLoanIntoPastAsync(_fixture, loanId, daysLate: 2);

        var json = await HttpJson.ReadAsync(
            await _fixture.Client.GetAsync($"/api/loans?memberId={memberId}"));

        var loan = Assert.Single(json.EnumerateArray());
        Assert.Equal(2, loan.GetProperty("DaysOverdue").GetInt32());
        Assert.Equal(JsonValueKind.Null, loan.GetProperty("ReturnedAt").ValueKind);
        Assert.False(loan.GetProperty("FinePaid").GetBoolean());
    }

    [Fact]
    public async Task MalformedJson_Returns400InvalidRequestBody()
    {
        using var content = new StringContent(
            "{\"memberId\":",
            Encoding.UTF8,
            "application/json");

        var response = await _fixture.Client.PostAsync("/api/loans", content);

        await HttpJson.AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "Invalid request body.");
    }

    [Fact]
    public async Task ConcurrentBorrows_SameBook_OnlyOneSucceeds()
    {
        var firstMemberId = await TestData.CreateMemberAsync(_fixture);
        var secondMemberId = await TestData.CreateMemberAsync(_fixture);
        var bookId = await TestData.CreateBookAsync(_fixture);

        var firstTask = _fixture.Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId = firstMemberId, bookId });
        var secondTask = _fixture.Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId = secondMemberId, bookId });

        var responses = await Task.WhenAll(firstTask, secondTask);

        try
        {
            Assert.Single(
                responses,
                response => response.StatusCode == HttpStatusCode.Created);

            var failed = Assert.Single(
                responses,
                response => response.StatusCode == HttpStatusCode.BadRequest);

            await HttpJson.AssertErrorAsync(
                failed,
                HttpStatusCode.BadRequest,
                "Book is already on loan.");

            var activeLoans = await _fixture.WithDbAsync(db => db.Loans.CountAsync(
                loan => loan.BookId == bookId && loan.ReturnedAt == null));

            Assert.Equal(1, activeLoans);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task ReturningAnAlreadyReturnedLoan_Returns400()
    {
        var memberId = await TestData.CreateMemberAsync(_fixture);
        var bookId = await TestData.CreateBookAsync(_fixture);
        var loanId = await BorrowAsync(memberId, bookId);

        var firstReturn = await _fixture.Client.PostAsync(
            $"/api/loans/{loanId}/return",
            content: null);
        Assert.Equal(HttpStatusCode.OK, firstReturn.StatusCode);

        var secondReturn = await _fixture.Client.PostAsync(
            $"/api/loans/{loanId}/return",
            content: null);

        await HttpJson.AssertErrorAsync(
            secondReturn,
            HttpStatusCode.BadRequest,
            "Loan has already been returned.");
    }

    private async Task<int> BorrowAsync(int memberId, int bookId)
    {
        var response = await _fixture.Client.PostAsJsonAsync(
            "/api/loans",
            new { memberId, bookId });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await HttpJson.ReadAsync(response);
        return json.GetProperty("LoanId").GetInt32();
    }
}
