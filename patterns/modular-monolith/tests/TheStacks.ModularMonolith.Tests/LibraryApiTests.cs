using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace TheStacks.ModularMonolith.Tests;

[Collection("api")]
public sealed class LibraryApiTests : ApiTestBase
{
    public LibraryApiTests(ModularMonolithFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task BorrowHappyPath_Returns201_AndMarksBookUnavailable()
    {
        var memberId = await Fixture.CreateMemberAsync();
        var bookId = await Fixture.CreateBookAsync();

        using var response = await PostBorrowAsync(memberId, bookId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var loan = await ReadJsonAsync(response);

        Assert.True(loan.GetProperty("LoanId").GetInt32() > 0);
        Assert.Equal(memberId, loan.GetProperty("MemberId").GetInt32());
        Assert.Equal(bookId, loan.GetProperty("BookId").GetInt32());

        var dueAt = loan.GetProperty("DueAt").GetDateTime();
        Assert.InRange(dueAt, DateTime.UtcNow.AddDays(13), DateTime.UtcNow.AddDays(15));

        var book = await GetBookAsync(bookId);
        Assert.False(book.GetProperty("IsAvailable").GetBoolean());

        var listedLoan = Assert.Single(await GetLoansAsync(memberId));
        Assert.Equal(loan.GetProperty("LoanId").GetInt32(), listedLoan.GetProperty("LoanId").GetInt32());
        Assert.StartsWith("Test Member ", listedLoan.GetProperty("MemberName").GetString());
        Assert.Equal(book.GetProperty("Title").GetString(), listedLoan.GetProperty("BookTitle").GetString());
        Assert.Equal(JsonValueKind.Null, listedLoan.GetProperty("ReturnedAt").ValueKind);
        Assert.Equal(0, listedLoan.GetProperty("DaysOverdue").GetInt32());
        Assert.False(listedLoan.GetProperty("FinePaid").GetBoolean());
        Assert.Equal(0m, listedLoan.GetProperty("FineAmount").GetDecimal());
    }

    [Fact]
    public async Task SecondBorrowOfSameBook_Returns400AlreadyOnLoan()
    {
        var firstMemberId = await Fixture.CreateMemberAsync();
        var secondMemberId = await Fixture.CreateMemberAsync();
        var bookId = await Fixture.CreateBookAsync();

        await BorrowAsync(firstMemberId, bookId);

        using var response = await PostBorrowAsync(secondMemberId, bookId);

        await AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "Book is already on loan.");

        Assert.Equal(1, await Fixture.CountActiveLoansForBookAsync(bookId));
    }

    [Fact]
    public async Task FilteredUniqueIndex_RejectsASecondActiveLoanEvenIfAvailabilityIsStale()
    {
        var firstMemberId = await Fixture.CreateMemberAsync();
        var secondMemberId = await Fixture.CreateMemberAsync();
        var bookId = await Fixture.CreateBookAsync();

        await BorrowAsync(firstMemberId, bookId);

        // Simulate stale catalogue state: the lending table's partial unique
        // index must still make a second active loan impossible.
        await Fixture.SetBookAvailableAsync(bookId, isAvailable: true);

        using var response = await PostBorrowAsync(secondMemberId, bookId);

        await AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "Book is already on loan.");

        Assert.Equal(1, await Fixture.CountActiveLoansForBookAsync(bookId));
    }

    [Fact]
    public async Task InactiveMember_Returns400Inactive()
    {
        var memberId = await Fixture.CreateMemberAsync(isActive: false);
        var bookId = await Fixture.CreateBookAsync();

        using var response = await PostBorrowAsync(memberId, bookId);

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "Member is inactive.");

        var book = await GetBookAsync(bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task FourthActiveLoan_Returns400LoanLimit()
    {
        var memberId = await Fixture.CreateMemberAsync();
        var bookIds = new List<int>();
        for (var i = 0; i < 4; i++)
        {
            bookIds.Add(await Fixture.CreateBookAsync());
        }

        await BorrowAsync(memberId, bookIds[0]);
        await BorrowAsync(memberId, bookIds[1]);
        await BorrowAsync(memberId, bookIds[2]);

        using var response = await PostBorrowAsync(memberId, bookIds[3]);

        await AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "Member has reached the active loan limit.");

        var fourthBook = await GetBookAsync(bookIds[3]);
        Assert.True(fourthBook.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task OverdueReturn_AssessesDaysLateAndFine()
    {
        var memberId = await Fixture.CreateMemberAsync();
        var bookId = await Fixture.CreateBookAsync();
        var borrowed = await BorrowAsync(memberId, bookId);
        var loanId = borrowed.GetProperty("LoanId").GetInt32();

        await Fixture.MoveLoanIntoPastAsync(loanId, daysLate: 5);

        using var response = await PostReturnAsync(loanId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var returned = await ReadJsonAsync(response);
        Assert.Equal(loanId, returned.GetProperty("LoanId").GetInt32());
        Assert.Equal(5, returned.GetProperty("DaysLate").GetInt32());
        Assert.Equal(2.50m, returned.GetProperty("FineAmount").GetDecimal());
        Assert.InRange(
            returned.GetProperty("ReturnedAt").GetDateTime(),
            DateTime.UtcNow.AddMinutes(-2),
            DateTime.UtcNow.AddMinutes(2));

        var loan = Assert.Single(await GetLoansAsync(memberId));
        Assert.Equal(2.50m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.False(loan.GetProperty("FinePaid").GetBoolean());
        Assert.Equal(JsonValueKind.String, loan.GetProperty("ReturnedAt").ValueKind);
        Assert.Equal(0, loan.GetProperty("DaysOverdue").GetInt32());

        var member = await GetMemberAsync(memberId);
        Assert.Equal(2.50m, member.GetProperty("OutstandingFines").GetDecimal());

        var book = await GetBookAsync(bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task ActiveOverdueLoan_ReportsWholeDaysOverdue()
    {
        var memberId = await Fixture.CreateMemberAsync();
        var bookId = await Fixture.CreateBookAsync();
        var borrowed = await BorrowAsync(memberId, bookId);
        var loanId = borrowed.GetProperty("LoanId").GetInt32();

        await Fixture.MoveLoanIntoPastAsync(loanId, daysLate: 3);

        var loan = Assert.Single(await GetLoansAsync(memberId));
        Assert.Equal(JsonValueKind.Null, loan.GetProperty("ReturnedAt").ValueKind);
        Assert.Equal(3, loan.GetProperty("DaysOverdue").GetInt32());
        Assert.Equal(0m, loan.GetProperty("FineAmount").GetDecimal());
    }

    [Fact]
    public async Task OnTimeReturn_HasZeroFine_AndIsRecordedPaid()
    {
        var memberId = await Fixture.CreateMemberAsync();
        var bookId = await Fixture.CreateBookAsync();
        var borrowed = await BorrowAsync(memberId, bookId);
        var loanId = borrowed.GetProperty("LoanId").GetInt32();

        using var response = await PostReturnAsync(loanId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var returned = await ReadJsonAsync(response);
        Assert.Equal(0, returned.GetProperty("DaysLate").GetInt32());
        Assert.Equal(0m, returned.GetProperty("FineAmount").GetDecimal());

        var loan = Assert.Single(await GetLoansAsync(memberId));
        Assert.Equal(0m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.True(loan.GetProperty("FinePaid").GetBoolean());

        var member = await GetMemberAsync(memberId);
        Assert.Equal(0m, member.GetProperty("OutstandingFines").GetDecimal());

        var book = await GetBookAsync(bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task ReturningTwice_Returns400AlreadyReturned()
    {
        var memberId = await Fixture.CreateMemberAsync();
        var bookId = await Fixture.CreateBookAsync();
        var borrowed = await BorrowAsync(memberId, bookId);
        var loanId = borrowed.GetProperty("LoanId").GetInt32();

        using (var first = await PostReturnAsync(loanId))
        {
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        }

        using var second = await PostReturnAsync(loanId);

        await AssertErrorAsync(
            second,
            HttpStatusCode.BadRequest,
            "Loan has already been returned.");
    }

    [Fact]
    public async Task UnpaidFine_BlocksBorrowing_AndPaymentClearsIt()
    {
        var memberId = await Fixture.CreateMemberAsync();
        var firstBookId = await Fixture.CreateBookAsync();
        var secondBookId = await Fixture.CreateBookAsync();

        var borrowed = await BorrowAsync(memberId, firstBookId);
        var loanId = borrowed.GetProperty("LoanId").GetInt32();
        await Fixture.MoveLoanIntoPastAsync(loanId, daysLate: 3);

        using (var returned = await PostReturnAsync(loanId))
        {
            Assert.Equal(HttpStatusCode.OK, returned.StatusCode);
            var body = await ReadJsonAsync(returned);
            Assert.Equal(1.50m, body.GetProperty("FineAmount").GetDecimal());
        }

        using (var blocked = await PostBorrowAsync(memberId, secondBookId))
        {
            await AssertErrorAsync(
                blocked,
                HttpStatusCode.BadRequest,
                "Member has unpaid fines.");
        }

        using (var paid = await PostPayFinesAsync(memberId))
        {
            Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
            var body = await ReadJsonAsync(paid);
            Assert.Equal(memberId, body.GetProperty("MemberId").GetInt32());
            Assert.Equal(1.50m, body.GetProperty("AmountPaid").GetDecimal());
        }

        var member = await GetMemberAsync(memberId);
        Assert.Equal(0m, member.GetProperty("OutstandingFines").GetDecimal());

        var paidLoan = Assert.Single(await GetLoansAsync(memberId));
        Assert.True(paidLoan.GetProperty("FinePaid").GetBoolean());

        var newLoan = await BorrowAsync(memberId, secondBookId);
        Assert.True(newLoan.GetProperty("LoanId").GetInt32() > 0);
    }

    [Fact]
    public async Task UnknownMemberBookAndLoan_Return404()
    {
        var memberId = await Fixture.CreateMemberAsync();
        var bookId = await Fixture.CreateBookAsync();

        using (var unknownMember = await PostBorrowAsync(999_999, bookId))
        {
            await AssertErrorAsync(
                unknownMember,
                HttpStatusCode.NotFound,
                "Member not found.");
        }

        using (var unknownBook = await PostBorrowAsync(memberId, 999_999))
        {
            await AssertErrorAsync(
                unknownBook,
                HttpStatusCode.NotFound,
                "Book not found.");
        }

        using (var unknownLoan = await PostReturnAsync(999_999))
        {
            await AssertErrorAsync(
                unknownLoan,
                HttpStatusCode.NotFound,
                "Loan not found.");
        }

        using (var unknownFines = await PostPayFinesAsync(999_999))
        {
            await AssertErrorAsync(
                unknownFines,
                HttpStatusCode.NotFound,
                "Member not found.");
        }
    }

    [Fact]
    public async Task GetLoans_FiltersByMember_AndReturnsEmptyArrayWhenNone()
    {
        var firstMemberId = await Fixture.CreateMemberAsync();
        var secondMemberId = await Fixture.CreateMemberAsync();
        var memberWithNoLoansId = await Fixture.CreateMemberAsync();
        var firstBookId = await Fixture.CreateBookAsync();
        var secondBookId = await Fixture.CreateBookAsync();

        var firstLoan = await BorrowAsync(firstMemberId, firstBookId);
        var secondLoan = await BorrowAsync(secondMemberId, secondBookId);

        var firstMembersLoans = await GetLoansAsync(firstMemberId);
        var onlyLoan = Assert.Single(firstMembersLoans);
        Assert.Equal(firstLoan.GetProperty("LoanId").GetInt32(), onlyLoan.GetProperty("LoanId").GetInt32());

        Assert.Empty(await GetLoansAsync(memberWithNoLoansId));

        var allLoans = await GetLoansAsync();
        Assert.Contains(allLoans, loan =>
            loan.GetProperty("LoanId").GetInt32() == firstLoan.GetProperty("LoanId").GetInt32());
        Assert.Contains(allLoans, loan =>
            loan.GetProperty("LoanId").GetInt32() == secondLoan.GetProperty("LoanId").GetInt32());
    }

    [Fact]
    public async Task JsonPropertyNames_ArePascalCase()
    {
        var memberId = await Fixture.CreateMemberAsync();
        var bookId = await Fixture.CreateBookAsync();
        var borrowed = await BorrowAsync(memberId, bookId);

        Assert.Equal(
            new[] { "LoanId", "MemberId", "BookId", "DueAt" },
            borrowed.EnumerateObject().Select(x => x.Name).ToArray());

        var book = await GetBookAsync(bookId);
        Assert.Equal(
            new[] { "BookId", "Title", "Author", "Isbn", "IsAvailable" },
            book.EnumerateObject().Select(x => x.Name).ToArray());

        var member = await GetMemberAsync(memberId);
        Assert.Equal(
            new[]
            {
                "MemberId", "FullName", "Email", "IsActive", "JoinedAt",
                "ActiveLoans", "OutstandingFines"
            },
            member.EnumerateObject().Select(x => x.Name).ToArray());

        var loan = Assert.Single(await GetLoansAsync(memberId));
        Assert.Equal(
            new[]
            {
                "LoanId", "MemberId", "MemberName", "BookId", "BookTitle",
                "BorrowedAt", "DueAt", "ReturnedAt", "FineAmount", "FinePaid",
                "DaysOverdue"
            },
            loan.EnumerateObject().Select(x => x.Name).ToArray());
    }

    [Fact]
    public async Task Metadata_And_Health_DescribeThePattern()
    {
        var health = await GetJsonAsync("/api/health");
        Assert.Equal("ok", health.GetProperty("status").GetString());
        Assert.Equal(Fixture.DatabaseName, health.GetProperty("database").GetString());
        Assert.Equal("modular-monolith", health.GetProperty("pattern").GetString());

        var meta = await GetJsonAsync("/api/meta");
        Assert.Equal("modular-monolith", meta.GetProperty("slug").GetString());
        Assert.Equal("Modular monolith", meta.GetProperty("name").GetString());
        Assert.Equal("Bounded contexts", meta.GetProperty("family").GetString());
        Assert.Equal(5090, meta.GetProperty("port").GetInt32());
        Assert.Equal("One process, firm boundaries.", meta.GetProperty("tagline").GetString());
        Assert.Equal(Fixture.DatabaseName, meta.GetProperty("database").GetString());
        Assert.Equal("patterns/modular-monolith", meta.GetProperty("source").GetString());

        var root = await GetJsonAsync("/");
        Assert.Equal("modular-monolith", root.GetProperty("pattern").GetString());
        Assert.Equal(
            "http://localhost:5080/?pattern=modular-monolith",
            root.GetProperty("hub").GetString());
    }

    [Fact]
    public async Task SeedData_MatchesTheContract()
    {
        var books = await GetArrayAsync("/api/books");

        var seedBooks = new[]
        {
            ("The Pragmatic Programmer", "Andrew Hunt & David Thomas", "978-0201616224"),
            ("Designing Data-Intensive Applications", "Martin Kleppmann", "978-1449373320"),
            ("Clean Code", "Robert C. Martin", "978-0132350884"),
            ("The Mythical Man-Month", "Frederick P. Brooks Jr.", "978-0201835953"),
            ("Refactoring", "Martin Fowler", "978-0134757599"),
            ("Working Effectively with Legacy Code", "Michael C. Feathers", "978-0131177055"),
            ("Domain-Driven Design", "Eric Evans", "978-0321125217"),
            ("SQL Server Query Tuning and Optimization", "Benjamin Nevarez", "978-1803242620")
        };

        foreach (var (title, author, isbn) in seedBooks)
        {
            var book = Assert.Single(
                books,
                candidate => candidate.GetProperty("Isbn").GetString() == isbn);
            Assert.Equal(title, book.GetProperty("Title").GetString());
            Assert.Equal(author, book.GetProperty("Author").GetString());
            Assert.True(book.GetProperty("IsAvailable").GetBoolean());
        }

        var titles = books.Select(book => book.GetProperty("Title").GetString()!).ToArray();
        Assert.Equal(
            titles.OrderBy(title => title, StringComparer.Ordinal).ToArray(),
            titles);

        var members = await GetArrayAsync("/api/members");
        var seedMembers = new[]
        {
            ("Ada Lovelace", "ada@example.com", true),
            ("Grace Hopper", "grace@example.com", true),
            ("Alan Turing", "alan@example.com", false)
        };

        foreach (var (fullName, email, isActive) in seedMembers)
        {
            var member = Assert.Single(
                members,
                candidate => candidate.GetProperty("Email").GetString() == email);
            Assert.Equal(fullName, member.GetProperty("FullName").GetString());
            Assert.Equal(isActive, member.GetProperty("IsActive").GetBoolean());
        }

        var names = members.Select(member => member.GetProperty("FullName").GetString()!).ToArray();
        Assert.Equal(
            names.OrderBy(name => name, StringComparer.Ordinal).ToArray(),
            names);
    }

    [Fact]
    public async Task MalformedJson_Returns400InvalidRequestBody()
    {
        using var response = await Client.PostAsync(
            "/api/loans",
            new StringContent("{\"memberId\":", Encoding.UTF8, "application/json"));

        await AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "Invalid request body.");
    }

    [Fact]
    public async Task ConcurrentBorrowsForOneMember_RespectTheLoanLimit()
    {
        var memberId = await Fixture.CreateMemberAsync();
        var bookIds = new List<int>();
        for (var i = 0; i < 4; i++)
        {
            bookIds.Add(await Fixture.CreateBookAsync());
        }

        var requests = bookIds
            .Select(bookId => new HttpRequestMessage(HttpMethod.Post, "/api/loans")
            {
                Content = JsonContent.Create(new { memberId, bookId })
            })
            .ToArray();

        var responses = await Task.WhenAll(
            requests.Select(request => Client.SendAsync(request)));

        try
        {
            Assert.Equal(3, responses.Count(response => response.StatusCode == HttpStatusCode.Created));
            var rejected = Assert.Single(
                responses,
                response => response.StatusCode == HttpStatusCode.BadRequest);

            await AssertErrorAsync(
                rejected,
                HttpStatusCode.BadRequest,
                "Member has reached the active loan limit.");

            Assert.Equal(3, await Fixture.CountActiveLoansForMemberAsync(memberId));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }

            foreach (var request in requests)
            {
                request.Dispose();
            }
        }
    }

    [Fact]
    public async Task ConcurrentBorrows_CreateAtMostOneActiveLoanForABook()
    {
        var firstMemberId = await Fixture.CreateMemberAsync();
        var secondMemberId = await Fixture.CreateMemberAsync();
        var bookId = await Fixture.CreateBookAsync();

        using var firstRequest = new HttpRequestMessage(HttpMethod.Post, "/api/loans")
        {
            Content = JsonContent.Create(new { memberId = firstMemberId, bookId })
        };
        using var secondRequest = new HttpRequestMessage(HttpMethod.Post, "/api/loans")
        {
            Content = JsonContent.Create(new { memberId = secondMemberId, bookId })
        };

        var responses = await Task.WhenAll(
            Client.SendAsync(firstRequest),
            Client.SendAsync(secondRequest));

        try
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
            var rejected = Assert.Single(
                responses,
                response => response.StatusCode == HttpStatusCode.BadRequest);

            await AssertErrorAsync(
                rejected,
                HttpStatusCode.BadRequest,
                "Book is already on loan.");

            Assert.Equal(1, await Fixture.CountActiveLoansForBookAsync(bookId));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }
}
