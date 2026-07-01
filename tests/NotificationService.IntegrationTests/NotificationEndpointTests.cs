using System.Net;
using System.Net.Http.Json;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using Xunit;

namespace NotificationService.IntegrationTests;

public class NotificationEndpointTests
{
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Invalid_level_returns_400()
    {
        await using var factory = new NotificationApiFactory();
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/notifications", new { level = "banana", source = "x" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Missing_level_returns_400()
    {
        await using var factory = new NotificationApiFactory();
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/notifications", new { source = "x", title = "no level" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Info_level_is_accepted_but_nothing_is_forwarded()
    {
        await using var factory = new NotificationApiFactory();
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/notifications", new
        {
            level = "info",
            source = "web",
            title = "User signed in",
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        // Give the background consumer time to (not) do anything.
        await Task.Delay(500);
        Assert.Equal(0, factory.Sink.Count);
    }

    [Fact]
    public async Task Warning_level_forwards_exactly_one_message()
    {
        await using var factory = new NotificationApiFactory();
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/notifications", new
        {
            level = "warning",
            source = "payments",
            title = "Latency spike",
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        Assert.True(await factory.Sink.WaitForCountAsync(1, WaitTimeout));
        await Task.Delay(200); // ensure no extra message sneaks in
        Assert.Equal(1, factory.Sink.Count);
        Assert.Equal("**[TestCategory]** Test alert message", factory.Sink.Messages[0]);
    }

    [Fact]
    public async Task Burst_of_fifteen_warnings_forwards_exactly_ten()
    {
        await using var factory = new NotificationApiFactory { PermitLimit = 10 };
        var client = factory.CreateClient();

        for (var i = 0; i < 15; i++)
        {
            var response = await client.PostAsJsonAsync("/notifications", new
            {
                level = "warning",
                source = "load-test",
                title = $"alert {i}",
            });
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        }

        // Exactly 10 are forwarded; the other 5 are dropped by the outbound limiter.
        Assert.True(await factory.Sink.WaitForCountAsync(10, WaitTimeout));
        await Task.Delay(500); // window is 60s, so the count must stay at 10
        Assert.Equal(10, factory.Sink.Count);
    }

    [Fact]
    public async Task Llm_failure_still_forwards_via_fallback_template()
    {
        using var llmServer = WireMockServer.Start();
        llmServer
            .Given(Request.Create().WithPath("/v1/chat/completions").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(500));

        await using var factory = new NotificationApiFactory
        {
            LlmClientOverride = null, // use the real OpenAiLlmClient against WireMock
            LlmBaseUrl = llmServer.Url + "/v1/",
        };
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/notifications", new
        {
            level = "error",
            source = "billing-api",
            title = "Payment failed",
            message = "Gateway timeout",
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        Assert.True(await factory.Sink.WaitForCountAsync(1, WaitTimeout));

        // The LLM returned 500, so the message is the fallback template, not an LLM message.
        var forwarded = factory.Sink.Messages[0];
        Assert.Equal("**[ERROR]** billing-api: Payment failed\nGateway timeout", forwarded);
    }
}