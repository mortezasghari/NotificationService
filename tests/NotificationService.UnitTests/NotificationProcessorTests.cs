using Microsoft.Extensions.Logging.Abstractions;
using NotificationService.Domain;
using NotificationService.Forwarding;
using NotificationService.Llm;
using NotificationService.Sinks;
using NSubstitute;
using Xunit;

namespace NotificationService.UnitTests;

public class NotificationProcessorTests
{
    [Fact]
    public async Task Uses_llm_result_when_llm_succeeds()
    {
        var llm = Substitute.For<ILlmClient>();
        llm.ClassifyAndComposeAsync(Arg.Any<Notification>(), Arg.Any<CancellationToken>())
            .Returns(new LlmResult { Category = "DiskSpace", Message = "Disk 95% full on node-3." });

        var sink = Substitute.For<INotificationSink>();
        string? forwarded = null;
        await sink.SendAsync(Arg.Do<string>(c => forwarded = c), Arg.Any<CancellationToken>());

        var processor = new NotificationProcessor(llm, sink, NullLogger<NotificationProcessor>.Instance);

        await processor.ProcessAsync(new Notification { Level = "warning" }, CancellationToken.None);

        Assert.Equal("**[DiskSpace]** Disk 95% full on node-3.", forwarded);
    }

    [Fact]
    public async Task Falls_back_to_template_when_llm_throws()
    {
        var llm = Substitute.For<ILlmClient>();
        llm.ClassifyAndComposeAsync(Arg.Any<Notification>(), Arg.Any<CancellationToken>())
            .Returns<Task<LlmResult>>(_ => throw new LlmException("boom"));

        var sink = Substitute.For<INotificationSink>();
        string? forwarded = null;
        await sink.SendAsync(Arg.Do<string>(c => forwarded = c), Arg.Any<CancellationToken>());

        var processor = new NotificationProcessor(llm, sink, NullLogger<NotificationProcessor>.Instance);

        var notification = new Notification
        {
            Level = "critical",
            Source = "auth-service",
            Title = "Outage",
            Message = "All logins failing",
        };

        await processor.ProcessAsync(notification, CancellationToken.None);

        // Still forwarded, via the fallback template built from the raw payload.
        Assert.Equal("**[CRITICAL]** auth-service: Outage\nAll logins failing", forwarded);
        await sink.Received(1).SendAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}