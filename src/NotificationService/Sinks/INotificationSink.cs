namespace NotificationService.Sinks;

/// <summary>A destination that a composed alert message is forwarded to.</summary>
public interface INotificationSink
{
    Task SendAsync(string content, CancellationToken cancellationToken);
}