using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using NotificationService.Domain;
using NotificationService.Forwarding;

namespace NotificationService.Endpoints;

public static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        // Inbound is unlimited: validate, enqueue, and return 202 immediately.
        app.MapPost("/notifications", async (
            Notification notification,
            NotificationQueue queue,
            CancellationToken cancellationToken) =>
        {
            if (!SeverityParser.TryParse(notification.Level, out var severity))
            {
                return Results.Problem(
                    title: "Invalid or missing 'level'.",
                    detail: "Expected one of: Trace, Debug, Info, Warning, Error, Critical (case-insensitive).",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            // Only "warning or higher" is forwarded; below Warning is accepted and dropped.
            if (severity >= Severity.Warning)
            {
                await queue.Writer.WriteAsync(notification, cancellationToken);
            }

            return Results.Accepted();
        });

        app.MapGet("/health", (ForwardingMetrics metrics) => Results.Ok(new
        {
            status = "healthy",
            forwarded = metrics.ForwardedCount,
            dropped = metrics.DroppedCount,
        }));
    }
}