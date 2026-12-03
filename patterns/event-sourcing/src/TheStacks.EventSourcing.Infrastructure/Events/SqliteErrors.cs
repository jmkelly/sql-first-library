using Microsoft.Data.Sqlite;

namespace TheStacks.EventSourcing.Infrastructure.Events;

internal static class SqliteErrors
{
    public static bool IsUniqueViolation(SqliteException exception, string tableOrIndexFragment) =>
        exception.SqliteErrorCode == 19
        && exception.Message.Contains(tableOrIndexFragment, StringComparison.OrdinalIgnoreCase);
}
