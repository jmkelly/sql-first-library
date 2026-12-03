using Microsoft.AspNetCore.Mvc;
using TheStacks.Layered.Application.Models;
using TheStacks.Layered.Application.Services;

namespace TheStacks.Layered.Web.Controllers;

[ApiController]
[Route("api/loans")]
public sealed class LoansController : ControllerBase
{
    private readonly ILibraryService _library;

    public LoansController(ILibraryService library)
    {
        _library = library;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LoanDto>>> GetLoans(
        [FromQuery] int? memberId,
        CancellationToken cancellationToken) =>
        Ok(await _library.GetLoansAsync(memberId, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<BorrowLoanResult>> Borrow(
        [FromBody] BorrowLoanRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _library.BorrowAsync(request, cancellationToken);
        return Created($"/api/loans/{result.LoanId}", result);
    }

    [HttpPost("{loanId:int}/return")]
    public async Task<ActionResult<ReturnLoanResult>> Return(
        int loanId,
        CancellationToken cancellationToken) =>
        Ok(await _library.ReturnAsync(loanId, cancellationToken));
}
