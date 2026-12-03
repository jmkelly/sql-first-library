using Microsoft.AspNetCore.Mvc;
using TheStacks.Layered.Application.Models;
using TheStacks.Layered.Application.Services;
using TheStacks.Layered.Web.Controllers;

namespace TheStacks.Layered.Tests;

/// <summary>
/// Unit tests with a recording application service. Together with the HTTP
/// tests and the composition test, these prove the controller path is
/// controller -> ILibraryService -> repository implementation.
/// </summary>
public sealed class ControllerDelegationTests
{
    [Fact]
    public async Task LoansController_Borrow_DelegatesToApplicationService()
    {
        var service = new RecordingLibraryService();
        var controller = new LoansController(service);
        var request = new BorrowLoanRequest(7, 9);

        var result = await controller.Borrow(request, CancellationToken.None);

        Assert.Same(request, service.BorrowRequest);
        var created = Assert.IsType<CreatedResult>(result.Result);
        var payload = Assert.IsType<BorrowLoanResult>(created.Value);
        Assert.Equal(7, payload.MemberId);
        Assert.Equal(9, payload.BookId);
        Assert.Equal($"/api/loans/{payload.LoanId}", created.Location);
    }

    [Fact]
    public async Task BooksController_GetBooks_DelegatesToApplicationService()
    {
        var service = new RecordingLibraryService();
        var controller = new BooksController(service);

        var result = await controller.GetBooks(CancellationToken.None);

        Assert.True(service.GetBooksCalled);
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var books = Assert.IsAssignableFrom<IReadOnlyList<BookDto>>(ok.Value);
        Assert.Empty(books);
    }

    [Fact]
    public async Task MembersController_PayFines_DelegatesToApplicationService()
    {
        var service = new RecordingLibraryService();
        var controller = new MembersController(service);

        var result = await controller.PayFines(11, CancellationToken.None);

        Assert.Equal(11, service.PayFinesMemberId);
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var payload = Assert.IsType<PayFinesResult>(ok.Value);
        Assert.Equal(11, payload.MemberId);
    }

    private sealed class RecordingLibraryService : ILibraryService
    {
        public bool GetBooksCalled { get; private set; }

        public BorrowLoanRequest? BorrowRequest { get; private set; }

        public int? PayFinesMemberId { get; private set; }

        public Task<IReadOnlyList<BookDto>> GetBooksAsync(
            CancellationToken cancellationToken = default)
        {
            GetBooksCalled = true;
            return Task.FromResult<IReadOnlyList<BookDto>>(Array.Empty<BookDto>());
        }

        public Task<IReadOnlyList<MemberDto>> GetMembersAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MemberDto>>(Array.Empty<MemberDto>());

        public Task<IReadOnlyList<LoanDto>> GetLoansAsync(
            int? memberId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LoanDto>>(Array.Empty<LoanDto>());

        public Task<BorrowLoanResult> BorrowAsync(
            BorrowLoanRequest request,
            CancellationToken cancellationToken = default)
        {
            BorrowRequest = request;

            return Task.FromResult(new BorrowLoanResult(
                42,
                request.MemberId,
                request.BookId,
                DateTime.UtcNow.AddDays(14)));
        }

        public Task<ReturnLoanResult> ReturnAsync(
            int loanId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ReturnLoanResult(
                loanId,
                0,
                0m,
                DateTime.UtcNow));

        public Task<PayFinesResult> PayFinesAsync(
            int memberId,
            CancellationToken cancellationToken = default)
        {
            PayFinesMemberId = memberId;
            return Task.FromResult(new PayFinesResult(memberId, 0m));
        }
    }
}
