using TheStacks.Ddd.Domain.Catalog;

namespace TheStacks.Ddd.Tests.Unit;

public sealed class BookTests
{
    [Fact]
    public void BorrowingTakesTheBookOffTheShelf()
    {
        var book = Book.Register("The Pragmatic Programmer", "Andrew Hunt & David Thomas", "978-0201616224");

        book.MarkBorrowed();

        Assert.False(book.IsAvailable);
    }

    [Fact]
    public void BorrowingAnUnavailableBookIsRejected()
    {
        var book = Book.Register("The Pragmatic Programmer", "Andrew Hunt & David Thomas", "978-0201616224");
        book.MarkBorrowed();

        var error = Assert.Throws<BookAlreadyOnLoanException>(book.MarkBorrowed);

        Assert.Equal("Book is already on loan.", error.Message);
    }

    [Fact]
    public void ReturningMakesTheBookAvailableAgain()
    {
        var book = Book.Register("The Pragmatic Programmer", "Andrew Hunt & David Thomas", "978-0201616224");
        book.MarkBorrowed();

        book.MarkReturned();

        Assert.True(book.IsAvailable);
    }
}
