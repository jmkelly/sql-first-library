using System.Text.Json.Serialization;

namespace TheStacks.Layered.Web.Models;

/// <summary>
/// The shared error body is deliberately lowercase: { "error": "..." }.
/// </summary>
public sealed record ErrorResponse(
    [property: JsonPropertyName("error")] string Error);
