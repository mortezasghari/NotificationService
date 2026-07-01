using System.Threading.RateLimiting;

namespace NotificationService.RateLimiting;

/// <summary>
/// Wraps a <see cref="SlidingWindowRateLimiter"/> that caps OUTBOUND (forwarded)
/// messages. A sliding window is used deliberately: unlike a fixed window it
/// cannot be defeated by a burst that straddles a window boundary, so no more
/// than <c>PermitLimit</c> messages are forwarded in any rolling window.
///
/// The queue limit is zero: when no permit is available <see cref="TryAcquire"/>
/// returns immediately so the caller can drop the message rather than queue it.
/// </summary>
public sealed class OutboundRateLimiter : IDisposable
{
    private readonly SlidingWindowRateLimiter _limiter;

    public OutboundRateLimiter(int permitLimit, TimeSpan window, int segmentsPerWindow, bool autoReplenishment = true)
    {
        _limiter = new SlidingWindowRateLimiter(new SlidingWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = window,
            SegmentsPerWindow = segmentsPerWindow,
            QueueLimit = 0,
            AutoReplenishment = autoReplenishment,
        });
    }

    /// <summary>Attempts to take one permit. Returns false immediately if none is available.</summary>
    public bool TryAcquire()
    {
        using RateLimitLease lease = _limiter.AttemptAcquire(1);
        return lease.IsAcquired;
    }

    /// <summary>
    /// Manually advances the sliding window. Only meaningful when the limiter
    /// was created with <c>autoReplenishment: false</c> (used in tests).
    /// </summary>
    public bool TryReplenish() => _limiter.TryReplenish();

    public void Dispose() => _limiter.Dispose();
}