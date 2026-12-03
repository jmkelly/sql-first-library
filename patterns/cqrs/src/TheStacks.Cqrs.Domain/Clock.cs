namespace TheStacks.Cqrs.Domain;

/// <summary>
/// Command timestamps are captured once per request and truncated to whole seconds,
/// matching the datetime2(0) columns and the reference implementation's timestamps.
/// </summary>
public static class Clock
{
    public static DateTime UtcNow()
    {
        var now = DateTime.UtcNow;
        return new DateTime(
            now.Ticks - (now.Ticks % TimeSpan.TicksPerSecond),
            DateTimeKind.Utc);
    }
}
