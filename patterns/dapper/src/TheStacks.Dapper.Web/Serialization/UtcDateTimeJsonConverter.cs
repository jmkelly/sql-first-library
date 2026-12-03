using System.Text.Json;
using System.Text.Json.Serialization;

namespace TheStacks.Dapper.Web.Serialization;

/// <summary>
/// SQLite stores dates as ISO 8601 text. Depending on the value and provider
/// version the parsed <see cref="DateTime"/> can be Unspecified; the demo
/// stores UTC, so write those values with a trailing Z instead of letting
/// System.Text.Json emit an offset-less timestamp.
/// </summary>
public sealed class UtcDateTimeJsonConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetDateTime();

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

        writer.WriteStringValue(utc);
    }
}
