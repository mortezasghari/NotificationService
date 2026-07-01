using System.Threading.Channels;
using NotificationService.Domain;

namespace NotificationService.Forwarding;

/// <summary>
/// In-process queue between the (unlimited) inbound endpoint and the single
/// background consumer. Unbounded with a single reader: the endpoint enqueues
/// and returns 202 immediately; exactly one consumer drains it.
/// </summary>
public sealed class NotificationQueue
{
    private readonly Channel<Notification> _channel =
        Channel.CreateUnbounded<Notification>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
        });

    public ChannelWriter<Notification> Writer => _channel.Writer;

    public ChannelReader<Notification> Reader => _channel.Reader;
}