using System.Net;

namespace TheStacks.Clean.Tests.Integration;

[Collection("clean-api")]
public sealed class ConcurrencyTests(CleanApiFixture fixture)
{
    private HttpClient Client => fixture.Client;

    [Fact]
    public async Task ConcurrentBorrowsForTheSameBook_CreateExactlyOneActiveLoan()
    {
        var firstMemberId = await fixture.CreateMemberAsync();
        var secondMemberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();

        var responses = await Task.WhenAll(
            ApiTestHelpers.PostBorrowAsync(Client, firstMemberId, bookId),
            ApiTestHelpers.PostBorrowAsync(Client, secondMemberId, bookId));

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Created));

            var rejected = Assert.Single(
                responses,
                response => response.StatusCode == HttpStatusCode.BadRequest);

            Assert.Equal("Book is already on loan.", await ApiTestHelpers.ReadErrorAsync(rejected));
            Assert.Equal(1, await fixture.CountActiveLoansForBookAsync(bookId));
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
