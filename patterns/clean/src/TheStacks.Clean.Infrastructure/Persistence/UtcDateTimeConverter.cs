using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace TheStacks.Clean.Infrastructure.Persistence;

internal static class UtcDateTimeConverter
{
    public static readonly ValueConverter<DateTime, DateTime> Converter = new(
        value => value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

    public static readonly ValueConverter<DateTime?, DateTime?> NullableConverter = new(
        value => value,
        value => value.HasValue
            ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
            : (DateTime?)null);
}
