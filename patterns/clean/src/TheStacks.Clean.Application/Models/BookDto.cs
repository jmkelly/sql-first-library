namespace TheStacks.Clean.Application.Models;

public sealed record BookDto(
    int BookId,
    string Title,
    string Author,
    string Isbn,
    bool IsAvailable);
