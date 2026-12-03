using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace TheStacks.EventSourcing.Tests;

[Collection("database")]
public sealed class ContractTests
{
    private readonly SqliteFixture _fixture;

    public ContractTests(SqliteFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task BorrowHappyPath_Returns201AndTakesTheBookOffTheShelf()
    {
        var memberId = await _fixture.Data.CreateMemberAsync();
        var bookId = await _fixture.Data.CreateBookAsync();

        var (status, body) = await PostJsonAsync("/api/loans", new { memberId, bookId });

        Assert.Equal(HttpStatusCode.Created, status);
        Assert.True(body.GetProperty("LoanId").GetInt32() > 0);
        Assert.Equal(memberId, body.GetProperty("MemberId").GetInt32());
        Assert.Equal(bookId, body.GetProperty("BookId").GetInt32());

        var dueAt = body.GetProperty("DueAt").GetDateTime().ToUniversalTime();
        Assert.InRange(dueAt, DateTime.UtcNow.AddDays(13.9), DateTime.UtcNow.AddDays(14.1));

        var book = Assert.Single(
            await _fixture.Queries.GetBooksAsync(),
            candidate => candidate.BookId == bookId);
        Assert.False(book.IsAvailable);

        var loan = Assert.Single(await _fixture.Queries.GetLoansAsync(memberId));
        Assert.Equal(body.GetProperty("LoanId").GetInt32(), loan.LoanId);
        Assert.StartsWith("Test Member", loan.MemberName);
        Assert.StartsWith("Test Book", loan.BookTitle);
        Assert.Null(loan.ReturnedAt);
        Assert.Equal(0, loan.DaysOverdue);
    }

    [Fact]
    public async Task SecondBorrowOfSameBook_Returns400()
    {
        var firstMemberId = await _fixture.Data.CreateMemberAsync();
        var secondMemberId = await _fixture.Data.CreateMemberAsync();
        var bookId = await _fixture.Data.CreateBookAsync();

        var (firstStatus, _) = await PostJsonAsync("/api/loans", new
        {
            memberId = firstMemberId,
            bookId
        });
        Assert.Equal(HttpStatusCode.Created, firstStatus);

        var (status, body) = await PostJsonAsync("/api/loans", new
        {
            memberId = secondMemberId,
            bookId
        });

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("Book is already on loan.", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task InactiveMember_Returns400()
    {
        var memberId = await _fixture.Data.CreateMemberAsync(isActive: false);
        var bookId = await _fixture.Data.CreateBookAsync();

        var (status, body) = await PostJsonAsync("/api/loans", new { memberId, bookId });

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("Member is inactive.", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task FourthActiveLoan_Returns400()
    {
        var memberId = await _fixture.Data.CreateMemberAsync();
        var books = new List<int>();
        for (var index = 0; index < 4; index++)
        {
            books.Add(await _fixture.Data.CreateBookAsync());
        }

        for (var index = 0; index < 3; index++)
        {
            var (status, _) = await PostJsonAsync("/api/loans", new
            {
                memberId,
                bookId = books[index]
            });
            Assert.Equal(HttpStatusCode.Created, status);
        }

        var (fourthStatus, body) = await PostJsonAsync("/api/loans", new
        {
            memberId,
            bookId = books[3]
        });

        Assert.Equal(HttpStatusCode.BadRequest, fourthStatus);
        Assert.Equal(
            "Member has reached the active loan limit.",
            body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task OverdueReturn_AssessesWholeDaysAndFine()
    {
        var clock = new MutableTimeProvider
        {
            UtcNow = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)
        };
        var service = _fixture.CreateService(clock);
        var memberId = await _fixture.Data.CreateMemberAsync();
        var bookId = await _fixture.Data.CreateBookAsync();

        var borrowed = await service.BorrowAsync(memberId, bookId);
        clock.UtcNow = clock.UtcNow.AddDays(20);

        var returned = await service.ReturnAsync(borrowed.LoanId);

        Assert.Equal(6, returned.DaysLate);
        Assert.Equal(3.00m, returned.FineAmount);

        var loan = Assert.Single(await _fixture.Queries.GetLoansAsync(memberId));
        Assert.NotNull(loan.ReturnedAt);
        Assert.Equal(3.00m, loan.FineAmount);
        Assert.False(loan.FinePaid);

        var member = Assert.Single(
            await _fixture.Queries.GetMembersAsync(),
            candidate => candidate.MemberId == memberId);
        Assert.Equal(3.00m, member.OutstandingFines);

        var book = Assert.Single(
            await _fixture.Queries.GetBooksAsync(),
            candidate => candidate.BookId == bookId);
        Assert.True(book.IsAvailable);
    }

    [Fact]
    public async Task OnTimeReturn_HasZeroFineAndIsRecordedPaid()
    {
        var memberId = await _fixture.Data.CreateMemberAsync();
        var bookId = await _fixture.Data.CreateBookAsync();
        var (_, borrowed) = await PostJsonAsync("/api/loans", new { memberId, bookId });
        var loanId = borrowed.GetProperty("LoanId").GetInt32();

        var (status, body) = await PostJsonAsync($"/api/loans/{loanId}/return", body: null);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(loanId, body.GetProperty("LoanId").GetInt32());
        Assert.Equal(0, body.GetProperty("DaysLate").GetInt32());
        Assert.Equal(0m, body.GetProperty("FineAmount").GetDecimal());
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("ReturnedAt").ValueKind);

        var loan = Assert.Single(await _fixture.Queries.GetLoansAsync(memberId));
        Assert.True(loan.FinePaid);
        Assert.Equal(0m, loan.FineAmount);

        var book = Assert.Single(
            await _fixture.Queries.GetBooksAsync(),
            candidate => candidate.BookId == bookId);
        Assert.True(book.IsAvailable);
    }

    [Fact]
    public async Task UnpaidFine_BlocksBorrowing_AndPayingClearsIt()
    {
        var clock = new MutableTimeProvider
        {
            UtcNow = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)
        };
        var service = _fixture.CreateService(clock);
        var memberId = await _fixture.Data.CreateMemberAsync();
        var firstBookId = await _fixture.Data.CreateBookAsync();
        var secondBookId = await _fixture.Data.CreateBookAsync();

        var borrowed = await service.BorrowAsync(memberId, firstBookId);
        clock.UtcNow = clock.UtcNow.AddDays(17);
        var returned = await service.ReturnAsync(borrowed.LoanId);
        Assert.Equal(3, returned.DaysLate);
        Assert.Equal(1.50m, returned.FineAmount);

        var (blockedStatus, blockedBody) = await PostJsonAsync("/api/loans", new
        {
            memberId,
            bookId = secondBookId
        });
        Assert.Equal(HttpStatusCode.BadRequest, blockedStatus);
        Assert.Equal(
            "Member has unpaid fines.",
            blockedBody.GetProperty("error").GetString());

        var (paidStatus, paidBody) = await PostJsonAsync(
            $"/api/members/{memberId}/pay-fines",
            body: null);
        Assert.Equal(HttpStatusCode.OK, paidStatus);
        Assert.Equal(memberId, paidBody.GetProperty("MemberId").GetInt32());
        Assert.Equal(1.50m, paidBody.GetProperty("AmountPaid").GetDecimal());

        var member = Assert.Single(
            await _fixture.Queries.GetMembersAsync(),
            candidate => candidate.MemberId == memberId);
        Assert.Equal(0m, member.OutstandingFines);
        Assert.True((await _fixture.Queries.GetLoansAsync(memberId)).Single().FinePaid);

        var (borrowStatus, _) = await PostJsonAsync("/api/loans", new
        {
            memberId,
            bookId = secondBookId
        });
        Assert.Equal(HttpStatusCode.Created, borrowStatus);
    }

    [Fact]
    public async Task UnknownMemberBookAndLoan_Return404WithTheContractMessages()
    {
        var memberId = await _fixture.Data.CreateMemberAsync();
        var bookId = await _fixture.Data.CreateBookAsync();

        var (memberStatus, memberBody) = await PostJsonAsync("/api/loans", new
        {
            memberId = 999_999_991,
            bookId
        });
        Assert.Equal(HttpStatusCode.NotFound, memberStatus);
        Assert.Equal("Member not found.", memberBody.GetProperty("error").GetString());

        var (bookStatus, bookBody) = await PostJsonAsync("/api/loans", new
        {
            memberId,
            bookId = 999_999_992
        });
        Assert.Equal(HttpStatusCode.NotFound, bookStatus);
        Assert.Equal("Book not found.", bookBody.GetProperty("error").GetString());

        var (loanStatus, loanBody) = await PostJsonAsync(
            "/api/loans/999999993/return",
            body: null);
        Assert.Equal(HttpStatusCode.NotFound, loanStatus);
        Assert.Equal("Loan not found.", loanBody.GetProperty("error").GetString());

        var (payStatus, payBody) = await PostJsonAsync(
            "/api/members/999999994/pay-fines",
            body: null);
        Assert.Equal(HttpStatusCode.NotFound, payStatus);
        Assert.Equal("Member not found.", payBody.GetProperty("error").GetString());
    }

    [Fact]
    public async Task ReturningAnAlreadyReturnedLoan_Returns400()
    {
        var memberId = await _fixture.Data.CreateMemberAsync();
        var bookId = await _fixture.Data.CreateBookAsync();
        var (_, borrowed) = await PostJsonAsync("/api/loans", new { memberId, bookId });
        var loanId = borrowed.GetProperty("LoanId").GetInt32();

        var (firstStatus, _) = await PostJsonAsync($"/api/loans/{loanId}/return", body: null);
        Assert.Equal(HttpStatusCode.OK, firstStatus);

        var (secondStatus, secondBody) = await PostJsonAsync(
            $"/api/loans/{loanId}/return",
            body: null);

        Assert.Equal(HttpStatusCode.BadRequest, secondStatus);
        Assert.Equal(
            "Loan has already been returned.",
            secondBody.GetProperty("error").GetString());
    }

    [Fact]
    public async Task PayFines_ClearsEveryUnpaidReturnedLoan()
    {
        var clock = new MutableTimeProvider
        {
            UtcNow = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero)
        };
        var service = _fixture.CreateService(clock);
        var memberId = await _fixture.Data.CreateMemberAsync();
        var firstBookId = await _fixture.Data.CreateBookAsync();
        var secondBookId = await _fixture.Data.CreateBookAsync();

        var first = await service.BorrowAsync(memberId, firstBookId);
        var second = await service.BorrowAsync(memberId, secondBookId);
        clock.UtcNow = clock.UtcNow.AddDays(17);

        Assert.Equal(1.50m, (await service.ReturnAsync(first.LoanId)).FineAmount);
        Assert.Equal(1.50m, (await service.ReturnAsync(second.LoanId)).FineAmount);

        var paid = await _fixture.Service.PayFinesAsync(memberId);

        Assert.Equal(3.00m, paid.AmountPaid);
        var loans = await _fixture.Queries.GetLoansAsync(memberId);
        Assert.Equal(2, loans.Count);
        Assert.All(loans, loan => Assert.True(loan.FinePaid));

        var member = Assert.Single(
            await _fixture.Queries.GetMembersAsync(),
            candidate => candidate.MemberId == memberId);
        Assert.Equal(0m, member.OutstandingFines);
    }

    [Fact]
    public async Task GetLoans_FiltersByMember_AndReturnsEmptyArrayWithoutLoans()
    {
        var firstMemberId = await _fixture.Data.CreateMemberAsync();
        var secondMemberId = await _fixture.Data.CreateMemberAsync();
        var memberWithoutLoans = await _fixture.Data.CreateMemberAsync();
        var firstBookId = await _fixture.Data.CreateBookAsync();
        var secondBookId = await _fixture.Data.CreateBookAsync();

        var (_, firstLoan) = await PostJsonAsync("/api/loans", new
        {
            memberId = firstMemberId,
            bookId = firstBookId
        });
        var (_, secondLoan) = await PostJsonAsync("/api/loans", new
        {
            memberId = secondMemberId,
            bookId = secondBookId
        });

        var firstMemberLoans = await GetArrayAsync($"/api/loans?memberId={firstMemberId}");
        var onlyFirst = Assert.Single(firstMemberLoans);
        Assert.Equal(
            firstLoan.GetProperty("LoanId").GetInt32(),
            onlyFirst.GetProperty("LoanId").GetInt32());

        var empty = await GetArrayAsync($"/api/loans?memberId={memberWithoutLoans}");
        Assert.Empty(empty);

        var all = await GetArrayAsync("/api/loans");
        Assert.Contains(all, loan =>
            loan.GetProperty("LoanId").GetInt32() == firstLoan.GetProperty("LoanId").GetInt32());
        Assert.Contains(all, loan =>
            loan.GetProperty("LoanId").GetInt32() == secondLoan.GetProperty("LoanId").GetInt32());
    }

    [Fact]
    public async Task SuccessJson_IsPascalCase()
    {
        var memberId = await _fixture.Data.CreateMemberAsync();
        var bookId = await _fixture.Data.CreateBookAsync();
        await PostJsonAsync("/api/loans", new { memberId, bookId });

        var books = await _fixture.Client.GetStringAsync("/api/books");
        Assert.Contains("\"BookId\"", books);
        Assert.Contains("\"IsAvailable\"", books);
        Assert.DoesNotContain("\"bookId\"", books);

        var members = await _fixture.Client.GetStringAsync("/api/members");
        Assert.Contains("\"MemberId\"", members);
        Assert.Contains("\"FullName\"", members);
        Assert.Contains("\"ActiveLoans\"", members);
        Assert.Contains("\"OutstandingFines\"", members);

        var loans = await _fixture.Client.GetStringAsync($"/api/loans?memberId={memberId}");
        Assert.Contains("\"LoanId\"", loans);
        Assert.Contains("\"MemberName\"", loans);
        Assert.Contains("\"BookTitle\"", loans);
        Assert.Contains("\"DaysOverdue\"", loans);
        Assert.DoesNotContain("\"loanId\"", loans);
    }

    [Fact]
    public async Task MalformedJson_Returns400InvalidRequestBody()
    {
        using var content = new StringContent(
            "{ \"memberId\": ",
            Encoding.UTF8,
            "application/json");
        using var response = await _fixture.Client.PostAsync("/api/loans", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Invalid request body.", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task MetadataAndHealth_DescribeThePattern()
    {
        var root = await GetJsonAsync("/");
        Assert.Equal("event-sourcing", root.GetProperty("pattern").GetString());
        Assert.Equal(
            "http://localhost:5080/?pattern=event-sourcing",
            root.GetProperty("hub").GetString());

        var meta = await GetJsonAsync("/api/meta");
        Assert.Equal("event-sourcing", meta.GetProperty("slug").GetString());
        Assert.Equal("Event sourcing", meta.GetProperty("name").GetString());
        Assert.Equal("Event log", meta.GetProperty("family").GetString());
        Assert.Equal(5089, meta.GetProperty("port").GetInt32());
        Assert.Equal("StacksEventSourcing", meta.GetProperty("database").GetString());
        Assert.Equal("patterns/event-sourcing", meta.GetProperty("source").GetString());

        var health = await GetJsonAsync("/api/health");
        Assert.Equal("ok", health.GetProperty("status").GetString());
        Assert.Equal("StacksEventSourcing", health.GetProperty("database").GetString());
        Assert.Equal("event-sourcing", health.GetProperty("pattern").GetString());
    }

    [Fact]
    public async Task ConcurrentBorrowsForOneBook_CannotCreateTwoActiveLoans()
    {
        var firstMemberId = await _fixture.Data.CreateMemberAsync();
        var secondMemberId = await _fixture.Data.CreateMemberAsync();
        var bookId = await _fixture.Data.CreateBookAsync();

        var results = await Task.WhenAll(
            PostJsonAsync("/api/loans", new { memberId = firstMemberId, bookId }),
            PostJsonAsync("/api/loans", new { memberId = secondMemberId, bookId }));

        Assert.Single(results, result => result.Status == HttpStatusCode.Created);
        var rejected = Assert.Single(results, result => result.Status == HttpStatusCode.BadRequest);
        Assert.Equal("Book is already on loan.", rejected.Body.GetProperty("error").GetString());

        var active = (await _fixture.Queries.GetLoansAsync(null))
            .Where(loan => loan.BookId == bookId && loan.ReturnedAt is null)
            .ToArray();
        Assert.Single(active);
    }

    private async Task<(HttpStatusCode Status, JsonElement Body)> PostJsonAsync(
        string path,
        object? body)
    {
        using var content = body is null ? null : JsonContent.Create(body);
        using var response = await _fixture.Client.PostAsync(path, content);
        return (response.StatusCode, await ReadJsonAsync(response));
    }

    private async Task<JsonElement> GetJsonAsync(string path)
    {
        using var response = await _fixture.Client.GetAsync(path);
        Assert.True(response.IsSuccessStatusCode, $"{path} returned {(int)response.StatusCode}.");
        return await ReadJsonAsync(response);
    }

    private async Task<JsonElement[]> GetArrayAsync(string path)
    {
        var body = await GetJsonAsync(path);
        return body.EnumerateArray().Select(element => element.Clone()).ToArray();
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
}
