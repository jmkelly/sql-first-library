using System.Text;
using System.Text.Json;
using TheStacks.EventSourcing.Domain.Events;

namespace TheStacks.EventSourcing.Infrastructure.Events;

/// <summary>
/// Event payloads carry a stable <c>$type</c> discriminator. The type string is
/// our own contract, not a CLR or assembly name, so renaming a namespace cannot
/// make old streams unreadable.
/// </summary>
public static class EventSerializer
{
    public const string TypePropertyName = "$type";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = null,
        PropertyNameCaseInsensitive = true
    };

    public static string TypeOf(LibraryEvent libraryEvent) => libraryEvent switch
    {
        BookAdded => LibraryEventTypes.BookAdded,
        MemberRegistered => LibraryEventTypes.MemberRegistered,
        LoanBorrowed => LibraryEventTypes.LoanBorrowed,
        LoanReturned => LibraryEventTypes.LoanReturned,
        LoanFinePaid => LibraryEventTypes.LoanFinePaid,
        _ => throw new InvalidOperationException(
            $"Unknown event type '{libraryEvent.GetType().Name}'.")
    };

    public static string Serialize(LibraryEvent libraryEvent)
    {
        var eventType = TypeOf(libraryEvent);
        var body = JsonSerializer.SerializeToUtf8Bytes(libraryEvent, libraryEvent.GetType(), Options);

        using var document = JsonDocument.Parse(body);
        using var buffer = new MemoryStream();

        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString(TypePropertyName, eventType);

            foreach (var property in document.RootElement.EnumerateObject())
            {
                property.WriteTo(writer);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    public static LibraryEvent Deserialize(string storedEventType, string payload)
    {
        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty(TypePropertyName, out var typeElement)
            || typeElement.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException("Event payload is missing its $type discriminator.");
        }

        var eventType = typeElement.GetString()!;
        if (!string.Equals(eventType, storedEventType, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Event payload type '{eventType}' does not match stored type '{storedEventType}'.");
        }

        var json = root.GetRawText();

        return eventType switch
        {
            LibraryEventTypes.BookAdded => JsonSerializer.Deserialize<BookAdded>(json, Options)!,
            LibraryEventTypes.MemberRegistered => JsonSerializer.Deserialize<MemberRegistered>(json, Options)!,
            LibraryEventTypes.LoanBorrowed => JsonSerializer.Deserialize<LoanBorrowed>(json, Options)!,
            LibraryEventTypes.LoanReturned => JsonSerializer.Deserialize<LoanReturned>(json, Options)!,
            LibraryEventTypes.LoanFinePaid => JsonSerializer.Deserialize<LoanFinePaid>(json, Options)!,
            _ => throw new InvalidOperationException($"Unknown event type '{eventType}'.")
        };
    }
}
