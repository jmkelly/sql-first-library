using Microsoft.AspNetCore.Mvc;
using TheStacks.Layered.Application.Models;
using TheStacks.Layered.Application.Services;

namespace TheStacks.Layered.Web.Controllers;

[ApiController]
[Route("api/books")]
public sealed class BooksController : ControllerBase
{
    private readonly ILibraryService _library;

    public BooksController(ILibraryService library)
    {
        _library = library;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BookDto>>> GetBooks(
        CancellationToken cancellationToken) =>
        Ok(await _library.GetBooksAsync(cancellationToken));
}
