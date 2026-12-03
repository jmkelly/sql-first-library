using System.Text.Json;
using TheStacks.ModularMonolith.Lending;

namespace TheStacks.ModularMonolith.Web;

internal static class ApiResults
{
    public static IResult Error(int statusCode, string message) =>
        Results.Json(new { error = message }, statusCode: statusCode);

    public static IResult InvalidBody() =>
        Error(StatusCodes.Status400BadRequest, "Invalid request body.");

    public static IResult FromBorrowFailure(BorrowStatus status) =>
        status switch
        {
            BorrowStatus.MemberNotFound =>
                Error(StatusCodes.Status404NotFound, "Member not found."),
            BorrowStatus.MemberInactive =>
                Error(StatusCodes.Status400BadRequest, "Member is inactive."),
            BorrowStatus.BookNotFound =>
                Error(StatusCodes.Status404NotFound, "Book not found."),
            BorrowStatus.BookAlreadyOnLoan =>
                Error(StatusCodes.Status400BadRequest, "Book is already on loan."),
            BorrowStatus.LoanLimitReached =>
                Error(StatusCodes.Status400BadRequest, "Member has reached the active loan limit."),
            BorrowStatus.UnpaidFines =>
                Error(StatusCodes.Status400BadRequest, "Member has unpaid fines."),
            _ => Error(
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred.")
        };

    public static IResult FromReturnFailure(ReturnStatus status) =>
        status switch
        {
            ReturnStatus.LoanNotFound =>
                Error(StatusCodes.Status404NotFound, "Loan not found."),
            ReturnStatus.AlreadyReturned =>
                Error(StatusCodes.Status400BadRequest, "Loan has already been returned."),
            _ => Error(
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred.")
        };

    public static IResult FromPayFinesFailure(PayFinesStatus status) =>
        status switch
        {
            PayFinesStatus.MemberNotFound =>
                Error(StatusCodes.Status404NotFound, "Member not found."),
            _ => Error(
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred.")
        };
}

internal static class RequestJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = null,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Reads the body explicitly so malformed JSON becomes the contract's
    /// 400 "Invalid request body." instead of a framework ProblemDetails.
    /// </summary>
    public static async Task<T?> ReadAsync<T>(
        HttpRequest request,
        CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            return await request.ReadFromJsonAsync<T>(Options, cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (BadHttpRequestException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
