using System.Text.Json.Serialization;
using NotificationService.Domain;

namespace NotificationService.Llm;

/// <summary>Structured result of a single classify-and-compose round trip.</summary>
public sealed record LlmResult
{
    [JsonPropertyName("category")]
    public string Category { get; init; } = "";

    [JsonPropertyName("message")]
    public string Message { get; init; } = "";
}

/// <summary>
/// Abstraction over the LLM. A single call both classifies the kind of
/// warning/error and composes the message to forward to Discord.
/// Implementations throw on any failure so the caller can fall back to a
/// templated message.
/// </summary>
public interface ILlmClient
{
    Task<LlmResult> ClassifyAndComposeAsync(Notification notification, CancellationToken cancellationToken);
}

/// <summary>Raised when the LLM response cannot be produced or parsed.</summary>
public sealed class LlmException(string message, Exception? inner = null) : Exception(message, inner);