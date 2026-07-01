using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NotificationService.RateLimiting;

namespace NotificationService.Forwarding;

/// <summary>
/// The single consumer of the notification channel. Being the sole owner of the
/// rate limiter means no lock contention and one place for resilience. For each
/// message it either acquires an outbound permit and forwards, or drops the
/// message (recording a metric) when the rate limit is exhausted.
/// </summary>
public sealed class ForwardingBackgroundService(
    NotificationQueue queue,
    OutboundRateLimiter rateLimiter,
    IServiceScopeFactory scopeFactory,
    ForwardingMetrics metrics,
    ILogger<ForwardingBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var notification in queue.Reader.ReadAllAsync(stoppingToken))
        {
            if (!rateLimiter.TryAcquire())
            {
                metrics.RecordDropped();
                logger.LogWarning(
                    "Outbound rate limit exceeded; dropping notification from {Source} (title: {Title})",
                    notification.Source,
                    notification.Title);
                continue;
            }

            try
            {
                // The processor pulls typed HttpClients (LLM, Discord); resolve it
                // in a fresh scope so their handler lifetimes are managed correctly.
                using var scope = scopeFactory.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<NotificationProcessor>();
                await processor.ProcessAsync(notification, stoppingToken);
                metrics.RecordForwarded();
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Failed to forward notification from {Source} (title: {Title})",
                    notification.Source,
                    notification.Title);
            }
        }
    }
}