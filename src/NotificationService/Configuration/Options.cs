namespace NotificationService.Configuration;

/// <summary>Configuration for the OpenAI-compatible LLM endpoint.</summary>
public sealed class LlmOptions
{
    public const string SectionName = "Llm";

    /// <summary>Base URL of the Chat Completions API, e.g. https://api.openai.com/v1/ .</summary>
    public string BaseUrl { get; set; } = "https://api.openai.com/v1/";

    /// <summary>API key. Comes from user-secrets / environment variables, never source.</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>Model name (the "GPT 5.4" from the brief maps here).</summary>
    public string Model { get; set; } = "gpt-5.4";

    /// <summary>Per-call timeout. On timeout the fallback template is used.</summary>
    public int TimeoutSeconds { get; set; } = 15;
}

/// <summary>Configuration for the Discord webhook sink.</summary>
public sealed class DiscordOptions
{
    public const string SectionName = "Discord";

    /// <summary>Full webhook URL. Comes from user-secrets / environment variables.</summary>
    public string WebhookUrl { get; set; } = "";
}

/// <summary>Configuration for the outbound (forwarding) rate limit.</summary>
public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimit";

    public int PermitLimit { get; set; } = 10;

    public int WindowSeconds { get; set; } = 60;

    /// <summary>Number of sliding-window segments; more segments = smoother sliding behaviour.</summary>
    public int SegmentsPerWindow { get; set; } = 6;
}