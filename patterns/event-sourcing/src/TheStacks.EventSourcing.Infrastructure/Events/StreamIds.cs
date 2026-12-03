namespace TheStacks.EventSourcing.Infrastructure.Events;

/// <summary>
/// Stream ids are the identity of an aggregate. Loan events intentionally do not
/// repeat their loan id: the stream the event lives in is the identity.
/// </summary>
public static class StreamIds
{
    public static string Loan(int loanId) => $"loan-{loanId}";

    public static string Book(int bookId) => $"book-{bookId}";

    public static string Member(int memberId) => $"member-{memberId}";

    public static int ParseLoanId(string streamId)
    {
        const string prefix = "loan-";

        if (!streamId.StartsWith(prefix, StringComparison.Ordinal)
            || !int.TryParse(streamId.AsSpan(prefix.Length), out var loanId)
            || loanId <= 0)
        {
            throw new ArgumentException($"'{streamId}' is not a valid loan stream id.", nameof(streamId));
        }

        return loanId;
    }
}
