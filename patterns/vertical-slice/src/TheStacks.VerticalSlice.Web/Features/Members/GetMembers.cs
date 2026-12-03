using Dapper;
using TheStacks.VerticalSlice.Web.Infrastructure;

namespace TheStacks.VerticalSlice.Web.Features.Members;

/// <summary>
/// Member register slice: active-loan count and outstanding fine total are
/// shaped by this slice's own query.
/// </summary>
public static class GetMembers
{
    private const string Sql = """
        SELECT
            m.MemberId,
            m.FullName,
            m.Email,
            m.IsActive,
            m.JoinedAt,
            (SELECT COUNT(*)
             FROM Loans AS l
             WHERE l.MemberId = m.MemberId
               AND l.ReturnedAt IS NULL) AS ActiveLoans,
            (SELECT CAST(COALESCE(SUM(l.FineAmount), 0) AS REAL)
             FROM Loans AS l
             WHERE l.MemberId = m.MemberId
               AND l.ReturnedAt IS NOT NULL
               AND l.FinePaid = 0) AS OutstandingFines
        FROM Members AS m
        ORDER BY m.FullName;
        """;

    public static IEndpointRouteBuilder MapGetMembers(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/members", HandleAsync);
        return app;
    }

    private static async Task<IResult> HandleAsync(
        SqliteConnectionFactory database,
        CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);

        var members = await connection.QueryAsync<MemberResponse>(
            new CommandDefinition(Sql, cancellationToken: cancellationToken));

        return Results.Ok(members);
    }

    public sealed class MemberResponse
    {
        public int MemberId { get; set; }

        public string FullName { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        public string JoinedAt { get; set; } = string.Empty;

        public int ActiveLoans { get; set; }

        public decimal OutstandingFines { get; set; }
    }
}
