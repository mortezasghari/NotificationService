using NotificationService.Domain;
using NotificationService.Forwarding;
using NotificationService.Llm;
using NotificationService.Sinks;
using Xunit;

namespace NotificationService.UnitTests;

public class AlertMessageAndSinkTests
{
    [Fact]
    public void FromLlm_formats_category_and_message()
    {
        var result = new LlmResult { Category = "DatabaseError", Message = "Connection pool exhausted." };

        var content = AlertMessageFactory.FromLlm(result);

        Assert.Equal("**[DatabaseError]** Connection pool exhausted.", content);
    }

    [Fact]
    public void Fallback_builds_template_from_raw_payload()
    {
        var notification = new Notification
        {
            Level = "error",
            Source = "billing-api",
            Title = "Payment failed",
            Message = "Gateway timeout after 30s",
        };

        var content = AlertMessageFactory.Fallback(notification);

        Assert.Equal("**[ERROR]** billing-api: Payment failed\nGateway timeout after 30s", content);
    }

    [Fact]
    public void Truncate_leaves_short_content_untouched()
    {
        const string content = "short message";

        Assert.Equal(content, DiscordWebhookSink.Truncate(content, DiscordWebhookSink.MaxContentLength));
    }

    [Fact]
    public void Truncate_caps_content_at_2000_characters()
    {
        var content = new string('x', 2500);

        var truncated = DiscordWebhookSink.Truncate(content, DiscordWebhookSink.MaxContentLength);

        Assert.Equal(2000, truncated.Length);
    }
}