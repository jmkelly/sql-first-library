using System.Globalization;

namespace TheStacks.EventSourcing.Infrastructure.Database;

/// <summary>
/// SQLite has no datetime type. All timestamps are stored as ISO 8601 UTC text
/// with millisecond precision, which also sorts lexically.
/// </summary>
public static class SqliteTime
{
    public static string Format(DateTime value) =>
        value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    public static DateTime Parse(string value) =>
        DateTime.Parse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
}
