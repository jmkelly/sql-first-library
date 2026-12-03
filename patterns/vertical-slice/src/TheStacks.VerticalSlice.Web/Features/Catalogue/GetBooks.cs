using Dapper;
using TheStacks.VerticalSlice.Web.Infrastructure;

namespace TheStacks.VerticalSlice.Web.Features.Catalogue;

/// <summary>
/// Catalogue slice: route, response shape, SQL and mapping together.
/// </summary>
public static class GetBooks
{
    private const string Sql = """
        SELECT
            BookId,
            Title,
            Author,
            Isbn,
            IsAvailable
        FROM Books
        ORDER BY Title;
        """;

    public static IEndpointRouteBuilder MapGetBooks(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/books", HandleAsync);
        return app;
    }

    private static async Task<IResult> HandleAsync(
        SqliteConnectionFactory database,
        CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);

        var books = await connection.QueryAsync<BookResponse>(
            new CommandDefinition(Sql, cancellationToken: cancellationToken));

        return Results.Ok(books);
    }

    public sealed class BookResponse
    {
        public int BookId { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Author { get; set; } = string.Empty;

        public string Isbn { get; set; } = string.Empty;

        public bool IsAvailable { get; set; }
    }
}
