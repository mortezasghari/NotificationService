using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using NotificationService.Configuration;
using NotificationService.Domain;

namespace NotificationService.Llm;

/// <summary>
/// <see cref="ILlmClient"/> backed by an OpenAI-compatible Chat Completions
/// endpoint. Makes a single round trip that asks the model to both classify
/// the notification and write the Discord message, returning ONLY JSON which we
/// parse. Any HTTP or parse failure throws <see cref="LlmException"/> so the
/// forwarder engages its fallback template.
/// </summary>
public sealed class OpenAiLlmClient(HttpClient http, IOptions<LlmOptions> options) : ILlmClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<LlmResult> ClassifyAndComposeAsync(Notification notification, CancellationToken cancellationToken)
    {
        var request = new ChatCompletionRequest
        {
            Model = options.Value.Model,
            Temperature = 0.2,
            ResponseFormat = new ResponseFormat("json_object"),
            Messages =
            [
                new ChatMessage("system", SystemPrompt),
                new ChatMessage("user", BuildUserPrompt(notification)),
            ],
        };

        HttpResponseMessage response;
        try
        {
            response = await http.PostAsJsonAsync("chat/completions", request, JsonOptions, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new LlmException("LLM request failed or timed out.", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new LlmException($"LLM returned HTTP {(int)response.StatusCode}.");
            }

            ChatCompletionResponse? completion;
            try
            {
                completion = await response.Content.ReadFromJsonAsync<ChatCompletionResponse>(JsonOptions, cancellationToken);
            }
            catch (Exception ex)
            {
                throw new LlmException("Could not read LLM response body.", ex);
            }

            var content = completion?.Choices is { Count: > 0 } choices ? choices[0].Message?.Content : null;
            if (string.IsNullOrWhiteSpace(content))
            {
                throw new LlmException("LLM returned no message content.");
            }

            LlmResult? result;
            try
            {
                result = JsonSerializer.Deserialize<LlmResult>(content, JsonOptions);
            }
            catch (JsonException ex)
            {
                throw new LlmException("LLM content was not valid JSON.", ex);
            }

            if (result is null || string.IsNullOrWhiteSpace(result.Message))
            {
                throw new LlmException("LLM JSON did not contain a usable message.");
            }

            return result;
        }
    }

    private const string SystemPrompt =
        "You are an alerting assistant for an engineering team. You receive a raw " +
        "notification payload. Classify what kind of warning or error it is and write a " +
        "concise, human-readable alert suitable for a Discord channel. Respond with ONLY a " +
        "JSON object of the exact form {\"category\": \"...\", \"message\": \"...\"} and nothing else.";

    private static string BuildUserPrompt(Notification n)
    {
        var sb = new StringBuilder();
        sb.Append("Notification payload:\n");
        sb.Append("level: ").Append(n.Level).Append('\n');
        sb.Append("source: ").Append(n.Source).Append('\n');
        sb.Append("title: ").Append(n.Title).Append('\n');
        sb.Append("message: ").Append(n.Message).Append('\n');

        if (n.Extra is { Count: > 0 })
        {
            sb.Append("additional fields:\n");
            foreach (var (key, value) in n.Extra)
            {
                sb.Append("  ").Append(key).Append(": ").Append(value.ToString()).Append('\n');
            }
        }

        return sb.ToString();
    }

    // --- OpenAI Chat Completions DTOs (snake_case fields as the API expects) ---

    private sealed record ChatCompletionRequest
    {
        [JsonPropertyName("model")]
        public required string Model { get; init; }

        [JsonPropertyName("messages")]
        public required IReadOnlyList<ChatMessage> Messages { get; init; }

        [JsonPropertyName("temperature")]
        public double Temperature { get; init; }

        [JsonPropertyName("response_format")]
        public ResponseFormat? ResponseFormat { get; init; }
    }

    private sealed record ChatMessage(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("content")] string Content);

    private sealed record ResponseFormat([property: JsonPropertyName("type")] string Type);

    private sealed record ChatCompletionResponse
    {
        [JsonPropertyName("choices")]
        public List<Choice>? Choices { get; init; }
    }

    private sealed record Choice
    {
        [JsonPropertyName("message")]
        public ChatMessage? Message { get; init; }
    }
}