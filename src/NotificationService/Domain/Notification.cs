using System.Text.Json;
using System.Text.Json.Serialization;

namespace NotificationService.Domain;

/// <summary>
/// The inbound notification payload. The named fields are the documented
/// contract; any additional fields are preserved in <see cref="Extra"/> so the
/// LLM (and the fallback template) can make use of them.
/// </summary>
public sealed class Notification
{
    [JsonPropertyName("level")]
    public string? Level { get; init; }

    [JsonPropertyName("source")]
    public string? Source { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    [JsonPropertyName("message")]
    public string? Message { get; init; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }
}