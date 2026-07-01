using System.Diagnostics.Metrics;

namespace NotificationService.Forwarding;

/// <summary>
/// Counters for the forwarding pipeline. Dropped messages (rate-limited) are
/// both emitted as a metric and kept as an in-process count so they can be
/// surfaced (e.g. on /health) and asserted in tests.
/// </summary>
public sealed class ForwardingMetrics
{
    private const string MeterName = "NotificationService.Forwarding";

    private readonly Counter<long> _forwarded;
    private readonly Counter<long> _dropped;

    private long _forwardedCount;
    private long _droppedCount;

    public ForwardingMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);
        _forwarded = meter.CreateCounter<long>("notifications.forwarded");
        _dropped = meter.CreateCounter<long>("notifications.dropped");
    }

    public void RecordForwarded()
    {
        _forwarded.Add(1);
        Interlocked.Increment(ref _forwardedCount);
    }

    public void RecordDropped()
    {
        _dropped.Add(1);
        Interlocked.Increment(ref _droppedCount);
    }

    public long ForwardedCount => Interlocked.Read(ref _forwardedCount);

    public long DroppedCount => Interlocked.Read(ref _droppedCount);
}