using TheStacks.Clean.Application.Abstractions.Persistence;
using TheStacks.Clean.Application.Models;

namespace TheStacks.Clean.Application.UseCases;

public sealed class GetBooks(IBookRepository books)
{
    public async Task<IReadOnlyList<BookDto>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var items = await books.ListAsync(cancellationToken);

        return items
            .Select(book => new BookDto(
                book.BookId,
                book.Title,
                book.Author,
                book.Isbn,
                book.IsAvailable))
            .ToArray();
    }
}
