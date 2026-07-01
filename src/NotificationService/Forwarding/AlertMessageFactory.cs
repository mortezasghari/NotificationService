using NotificationService.Domain;
using NotificationService.Llm;

namespace NotificationService.Forwarding;

/// <summary>
/// Builds the Discord message text. There are two paths: the normal path from
/// an <see cref="LlmResult"/>, and the fallback template built straight from the
/// raw payload when the LLM is unavailable.
/// </summary>
public static class AlertMessageFactory
{
    /// <summary>Normal path: format the LLM's category + message.</summary>
    public static string FromLlm(LlmResult result) =>
        $"**[{result.Category}]** {result.Message}";

    /// <summary>
    /// Fallback path (LLM failed or timed out): a templated alert built from the
    /// raw payload so the alerting path never goes silent.
    /// </summary>
    public static string Fallback(Notification notification)
    {
        var level = string.IsNullOrWhiteSpace(notification.Level)
            ? "ALERT"
            : notification.Level.ToUpperInvariant();
        var source = string.IsNullOrWhiteSpace(notification.Source) ? "unknown source" : notification.Source;
        var title = string.IsNullOrWhiteSpace(notification.Title) ? "(no title)" : notification.Title;
        var body = string.IsNullOrWhiteSpace(notification.Message) ? "" : $"\n{notification.Message}";

        return $"**[{level}]** {source}: {title}{body}";
    }
}