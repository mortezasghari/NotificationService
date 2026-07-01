using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using NotificationService.Configuration;

namespace NotificationService.Sinks;

/// <summary>
/// Posts <c>{"content": "..."}</c> to a configured Discord webhook. Content is
/// truncated to Discord's hard 2000-character limit.
/// </summary>
public sealed class DiscordWebhookSink(HttpClient http, IOptions<DiscordOptions> options) : INotificationSink
{
    public const int MaxContentLength = 2000;

    public async Task SendAsync(string content, CancellationToken cancellationToken)
    {
        var payload = new DiscordMessage(Truncate(content, MaxContentLength));
        using var response = await http.PostAsJsonAsync(options.Value.WebhookUrl, payload, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Truncates <paramref name="content"/> to at most <paramref name="max"/> characters.</summary>
    public static string Truncate(string content, int max) =>
        content.Length <= max ? content : content[..max];

    private sealed record DiscordMessage([property: JsonPropertyName("content")] string Content);
}