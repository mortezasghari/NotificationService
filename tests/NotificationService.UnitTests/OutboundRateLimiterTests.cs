using NotificationService.RateLimiting;
using Xunit;

namespace NotificationService.UnitTests;

public class OutboundRateLimiterTests
{
    [Fact]
    public void First_ten_acquire_eleventh_is_rejected_within_window()
    {
        // Large window, auto-replenishment off so no time-based recovery interferes.
        using var limiter = new OutboundRateLimiter(
            permitLimit: 10,
            window: TimeSpan.FromSeconds(60),
            segmentsPerWindow: 6,
            autoReplenishment: false);

        for (var i = 0; i < 10; i++)
        {
            Assert.True(limiter.TryAcquire(), $"permit {i + 1} should be granted");
        }

        Assert.False(limiter.TryAcquire()); // 11th within the same window
    }

    [Fact]
    public async Task Permits_recover_after_the_window_elapses()
    {
        // Short real window so recovery can be observed deterministically.
        using var limiter = new OutboundRateLimiter(
            permitLimit: 10,
            window: TimeSpan.FromSeconds(2),
            segmentsPerWindow: 1,
            autoReplenishment: true);

        for (var i = 0; i < 10; i++)
        {
            Assert.True(limiter.TryAcquire());
        }

        Assert.False(limiter.TryAcquire());

        // After the window fully elapses the permits are replenished.
        await Task.Delay(TimeSpan.FromSeconds(2.5));

        Assert.True(limiter.TryAcquire());
    }
}