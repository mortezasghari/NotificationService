using Microsoft.Extensions.Logging;
using NotificationService.Domain;
using NotificationService.Llm;
using NotificationService.Sinks;

namespace NotificationService.Forwarding;

/// <summary>
/// Composes a message for a single notification and forwards it to the sink.
/// If the LLM call fails or times out we fall back to a templated message and
/// STILL forward it — the alerting path must never go silent because the LLM
/// had a blip.
/// </summary>
public sealed class NotificationProcessor(
    ILlmClient llm,
    INotificationSink sink,
    ILogger<NotificationProcessor> logger)
{
    public async Task ProcessAsync(Notification notification, CancellationToken cancellationToken)
    {
        string content;
        try
        {
            var result = await llm.ClassifyAndComposeAsync(notification, cancellationToken);
            content = AlertMessageFactory.FromLlm(result);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "LLM call failed for notification from {Source}; forwarding fallback template",
                notification.Source);
            content = AlertMessageFactory.Fallback(notification);
        }

        await sink.SendAsync(content, cancellationToken);
    }
}