using System.Net.Http.Headers;
using Microsoft.Extensions.Options;
using NotificationService.Configuration;
using NotificationService.Endpoints;
using NotificationService.Forwarding;
using NotificationService.Llm;
using NotificationService.RateLimiting;
using NotificationService.Sinks;

var builder = WebApplication.CreateBuilder(args);

// User-secrets are added by the host only in the Development environment. Load
// them explicitly (optional = a no-op if the store is absent, e.g. in real
// deployments) so locally stored secrets work no matter which environment the
// app is launched in. Environment variables still take precedence over them.
builder.Configuration.AddUserSecrets<Program>(optional: true);

// --- Configuration (appsettings + environment variables + user-secrets) ---
builder.Services.AddOptions<LlmOptions>()
    .Bind(builder.Configuration.GetSection(LlmOptions.SectionName));
builder.Services.AddOptions<DiscordOptions>()
    .Bind(builder.Configuration.GetSection(DiscordOptions.SectionName));
builder.Services.AddOptions<RateLimitOptions>()
    .Bind(builder.Configuration.GetSection(RateLimitOptions.SectionName));

// --- Forwarding pipeline ---
builder.Services.AddSingleton<NotificationQueue>();
builder.Services.AddSingleton<ForwardingMetrics>();
builder.Services.AddSingleton(sp =>
{
    var opts = sp.GetRequiredService<IOptions<RateLimitOptions>>().Value;
    return new OutboundRateLimiter(
        opts.PermitLimit,
        TimeSpan.FromSeconds(opts.WindowSeconds),
        opts.SegmentsPerWindow);
});
builder.Services.AddScoped<NotificationProcessor>();
builder.Services.AddHostedService<ForwardingBackgroundService>();

// --- LLM (OpenAI-compatible typed HttpClient) ---
builder.Services.AddHttpClient<ILlmClient, OpenAiLlmClient>((sp, client) =>
{
    var opts = sp.GetRequiredService<IOptions<LlmOptions>>().Value;
    if (!string.IsNullOrWhiteSpace(opts.BaseUrl))
    {
        var baseUrl = opts.BaseUrl.EndsWith('/') ? opts.BaseUrl : opts.BaseUrl + "/";
        client.BaseAddress = new Uri(baseUrl);
    }

    if (!string.IsNullOrWhiteSpace(opts.ApiKey))
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", opts.ApiKey);
    }

    client.Timeout = TimeSpan.FromSeconds(opts.TimeoutSeconds);
});

// --- Discord sink (typed HttpClient) ---
builder.Services.AddHttpClient<INotificationSink, DiscordWebhookSink>();

var app = builder.Build();

app.MapNotificationEndpoints();

// Fail loud, not silent: warn at startup if a secret is missing so a
// misconfiguration is obvious instead of surfacing later as failed forwards.
{
    var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    var llmOptions = app.Services.GetRequiredService<IOptions<LlmOptions>>().Value;
    var discordOptions = app.Services.GetRequiredService<IOptions<DiscordOptions>>().Value;

    if (string.IsNullOrWhiteSpace(llmOptions.ApiKey))
    {
        logger.LogWarning(
            "Llm:ApiKey is not configured; LLM calls will fail and forwarding will use the fallback template. " +
            "Set it via user-secrets or the Llm__ApiKey environment variable.");
    }

    if (string.IsNullOrWhiteSpace(discordOptions.WebhookUrl))
    {
        logger.LogWarning(
            "Discord:WebhookUrl is not configured; forwarded alerts cannot be delivered. " +
            "Set it via user-secrets or the Discord__WebhookUrl environment variable.");
    }
}

app.Run();

// Exposed so the integration test project can use WebApplicationFactory<Program>.
public partial class Program;