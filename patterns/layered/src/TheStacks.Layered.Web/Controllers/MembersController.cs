using Microsoft.AspNetCore.Mvc;
using TheStacks.Layered.Application.Models;
using TheStacks.Layered.Application.Services;

namespace TheStacks.Layered.Web.Controllers;

[ApiController]
[Route("api/members")]
public sealed class MembersController : ControllerBase
{
    private readonly ILibraryService _library;

    public MembersController(ILibraryService library)
    {
        _library = library;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MemberDto>>> GetMembers(
        CancellationToken cancellationToken) =>
        Ok(await _library.GetMembersAsync(cancellationToken));

    [HttpPost("{memberId:int}/pay-fines")]
    public async Task<ActionResult<PayFinesResult>> PayFines(
        int memberId,
        CancellationToken cancellationToken) =>
        Ok(await _library.PayFinesAsync(memberId, cancellationToken));
}
