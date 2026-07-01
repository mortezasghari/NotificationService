using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NotificationService.Llm;
using NotificationService.Sinks;

namespace NotificationService.IntegrationTests;

/// <summary>
/// WebApplicationFactory wired for tests: the Discord sink is always replaced by
/// an in-memory <see cref="RecordingSink"/>, and the LLM is either an injected
/// stub (default) or the real client pointed at a WireMock server (set
/// <see cref="LlmClientOverride"/> to null and <see cref="LlmBaseUrl"/>).
/// No test ever touches a real network endpoint.
/// </summary>
public sealed class NotificationApiFactory : WebApplicationFactory<Program>
{
    public RecordingSink Sink { get; } = new();

    /// <summary>When non-null, replaces <see cref="ILlmClient"/> with this stub.</summary>
    public ILlmClient? LlmClientOverride { get; set; } =
        StubLlmClient.Returning("TestCategory", "Test alert message");

    /// <summary>Base URL for the real LLM client (used when the override is null).</summary>
    public string LlmBaseUrl { get; set; } = "http://127.0.0.1:1/v1/";

    public int PermitLimit { get; set; } = 10;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, cfg) =>
        {
            cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Llm:BaseUrl"] = LlmBaseUrl,
                ["Llm:ApiKey"] = "test-key",
                ["Llm:Model"] = "test-model",
                ["Llm:TimeoutSeconds"] = "5",
                ["Discord:WebhookUrl"] = "http://127.0.0.1:1/discord",
                ["RateLimit:PermitLimit"] = PermitLimit.ToString(),
                ["RateLimit:WindowSeconds"] = "60",
                ["RateLimit:SegmentsPerWindow"] = "6",
            });
        });

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<INotificationSink>();
            services.AddSingleton<INotificationSink>(Sink);

            if (LlmClientOverride is not null)
            {
                services.RemoveAll<ILlmClient>();
                services.AddSingleton(LlmClientOverride);
            }
        });
    }
}