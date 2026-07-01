using System.Collections.Concurrent;
using System.Diagnostics;
using NotificationService.Domain;
using NotificationService.Llm;
using NotificationService.Sinks;

namespace NotificationService.IntegrationTests;

/// <summary>In-memory sink that records forwarded messages for assertions.</summary>
public sealed class RecordingSink : INotificationSink
{
    private readonly ConcurrentQueue<string> _messages = new();

    public IReadOnlyList<string> Messages => _messages.ToArray();

    public int Count => _messages.Count;

    public Task SendAsync(string content, CancellationToken cancellationToken)
    {
        _messages.Enqueue(content);
        return Task.CompletedTask;
    }

    /// <summary>Polls until at least <paramref name="expected"/> messages arrive or the timeout elapses.</summary>
    public async Task<bool> WaitForCountAsync(int expected, TimeSpan timeout)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            if (_messages.Count >= expected)
            {
                return true;
            }

            await Task.Delay(20);
        }

        return _messages.Count >= expected;
    }
}

/// <summary>Deterministic LLM stub for the happy-path integration tests.</summary>
public sealed class StubLlmClient(LlmResult result) : ILlmClient
{
    public static StubLlmClient Returning(string category, string message) =>
        new(new LlmResult { Category = category, Message = message });

    public Task<LlmResult> ClassifyAndComposeAsync(Notification notification, CancellationToken cancellationToken) =>
        Task.FromResult(result);
}