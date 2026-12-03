using TheStacks.Ddd.Domain.Common;

namespace TheStacks.Ddd.Domain.Lending;

public readonly record struct DueDate
{
    public DueDate(DateTime value) => Value = Utc.Normalize(value);

    public DateTime Value { get; }

    public static DueDate From(DateTime value) => new(value);

    /// <summary>
    /// Whole UTC days past the due date, matching the calendar-day difference
    /// used by the other patterns. Zero when the loan is still on time.
    /// </summary>
    public int DaysLateAt(DateTime now)
    {
        var current = Utc.Normalize(now);

        if (current <= Value)
        {
            return 0;
        }

        return (current.Date - Value.Date).Days;
    }
}
