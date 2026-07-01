# NotificationService

An HTTP service that receives notifications, and for anything **warning-level or
higher** uses an LLM to classify the kind of warning/error and compose a
human-readable alert, then forwards that alert to a Discord channel via webhook.
Outbound forwarding is capped at **10 messages per minute** using a sliding
window; inbound requests are unlimited. The service is built on .NET 10 with a
Minimal API front end, an in-process channel, and a single background consumer
that owns the rate limiter and the LLM/Discord resilience logic.

## Architecture at a glance

```
POST /notifications ──▶ validate level ──▶ 202 Accepted
                             │ (>= Warning)
                             ▼
                     System.Threading.Channels  (unbounded, single reader)
                             │
                             ▼
        ForwardingBackgroundService  (single consumer)
                             │
                 outbound rate limiter (sliding window 10/60s)
              ┌──────────────┴───────────────┐
        permit granted                    no permit
              │                               │
     LLM classify+compose            drop + increment metric
       (fallback template
        on failure/timeout)
              │
        Discord webhook sink  (truncate to 2000 chars)
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (this repo was built and
  tested against `10.0.300`).

## Running locally

```bash
# from the repository root
dotnet run --project src/NotificationService
```

By default the app listens on the Kestrel dev ports printed at startup (e.g.
`http://localhost:5xxx`). Set the secrets first (see below) if you want real
Discord/LLM traffic; without them the service still runs, but outbound calls will
fail and be logged (the pipeline itself keeps working).

## Running the tests

```bash
dotnet test
```

This runs both the unit tests (`tests/NotificationService.UnitTests`) and the
integration tests (`tests/NotificationService.IntegrationTests`). The tests never
hit the real network — the Discord sink is replaced with an in-memory recorder,
and the LLM is either an injected stub or a local WireMock server.

## Configuration

All configuration is read from `appsettings.json`, environment variables, and
user-secrets (in that increasing order of precedence). **No secrets are committed
to the repository** — the checked-in `appsettings.json` has empty secret values.

| Key                       | Environment variable         | Description                                             | Default                       |
| ------------------------- | ---------------------------- | ------------------------------------------------------- | ----------------------------- |
| `Llm:BaseUrl`             | `Llm__BaseUrl`               | OpenAI-compatible Chat Completions base URL             | `https://api.openai.com/v1/`  |
| `Llm:ApiKey`              | `Llm__ApiKey`                | **Secret.** API key sent as `Authorization: Bearer`     | _(empty)_                     |
| `Llm:Model`               | `Llm__Model`                 | Model name (the brief's "GPT 5.4" maps here)            | `gpt-5.4`                     |
| `Llm:TimeoutSeconds`      | `Llm__TimeoutSeconds`        | Per-call LLM timeout; on timeout the fallback is used   | `15`                          |
| `Discord:WebhookUrl`      | `Discord__WebhookUrl`        | **Secret.** Discord webhook URL to POST alerts to       | _(empty)_                     |
| `RateLimit:PermitLimit`   | `RateLimit__PermitLimit`     | Max outbound messages per window                        | `10`                          |
| `RateLimit:WindowSeconds` | `RateLimit__WindowSeconds`   | Sliding window length in seconds                        | `60`                          |
| `RateLimit:SegmentsPerWindow` | `RateLimit__SegmentsPerWindow` | Sliding-window granularity                        | `6`                           |

### Where secrets go

Secrets (`Llm:ApiKey`, `Discord:WebhookUrl`) should **never** be placed in
`appsettings.json`. Use one of:

```bash
# Option A: .NET user-secrets (local dev)
dotnet user-secrets --project src/NotificationService set "Llm:ApiKey" "sk-..."
dotnet user-secrets --project src/NotificationService set "Discord:WebhookUrl" "https://discord.com/api/webhooks/..."

# Option B: environment variables (double underscore = section separator)
export Llm__ApiKey="sk-..."
export Discord__WebhookUrl="https://discord.com/api/webhooks/..."
```

> **Note on environments.** By default ASP.NET Core only loads user-secrets in the
> `Development` environment, so a published binary (which defaults to
> `Production`) would silently see empty secrets. This app calls
> `AddUserSecrets` explicitly so the local secret store is picked up in **any**
> environment; the store is optional, so real deployments that rely on
> environment variables are unaffected. If a secret is missing, a warning is
> logged at startup rather than failing silently. Precedence (lowest → highest):
> `appsettings.json` → user-secrets → environment variables.

## Endpoint contract

### `POST /notifications`

Body (JSON). `level` is required; `source`, `title`, `message` are conventional;
any additional fields are preserved and passed to the LLM.

```json
{
  "level": "warning",
  "source": "payments-api",
  "title": "Elevated error rate",
  "message": "5xx rate above 2% for 3 minutes",
  "region": "eu-west-1"
}
```

| Situation                                   | Response |
| ------------------------------------------- | -------- |
| Invalid or missing `level`                  | `400 Bad Request` |
| Valid `level` **below** Warning             | `202 Accepted`, nothing forwarded |
| Valid `level` **>= Warning**                | `202 Accepted`, enqueued for forwarding |

### `GET /health`

Returns `200 OK` with a small JSON body including the number of forwarded and
dropped (rate-limited) messages.

### Sample requests

Info notification (accepted, not forwarded):

```bash
curl -i -X POST http://localhost:5000/notifications \
  -H "Content-Type: application/json" \
  -d '{"level":"info","source":"web","title":"User signed in"}'
# HTTP/1.1 202 Accepted
```

Warning notification (accepted and forwarded to Discord via the LLM):

```bash
curl -i -X POST http://localhost:5000/notifications \
  -H "Content-Type: application/json" \
  -d '{"level":"warning","source":"payments-api","title":"Elevated error rate","message":"5xx rate above 2% for 3 minutes"}'
# HTTP/1.1 202 Accepted
```

## Design decisions & assumptions

- **The rate limit is outbound, not inbound.** Inbound HTTP is unlimited; only
  the messages forwarded to Discord are capped. This is what actually protects
  the downstream (Discord) and matches the intent of an alerting throttle.

- **Sliding window, not fixed.** Implemented with
  `System.Threading.RateLimiting.SlidingWindowRateLimiter` (`PermitLimit = 10`,
  `Window = 60s`). A fixed window can be defeated by a burst that straddles the
  boundary (10 at 0:59 + 10 at 1:00); a sliding window guarantees no more than 10
  in *any* rolling minute.

- **Severity is ordinal:** `Trace < Debug < Info < Warning < Error < Critical`.
  Levels are parsed case-insensitively. "Warning or higher" (`>= Warning`)
  triggers forwarding; anything below does not. An **unknown or missing level
  returns HTTP 400** so bad payloads fail fast and loudly. Only the six named
  levels are accepted — numeric input (`"3"`) and unknown words (`"warn"`) are
  rejected.

- **Drop on limit, don't queue.** When the outbound limit is hit the message is
  **dropped** and a counter/metric is incremented (`notifications.dropped`, also
  surfaced on `/health`). In an alerting system a stale alert is worthless;
  queueing indefinitely would deliver alerts long after they matter and could
  grow unbounded during an incident. Dropping (and counting) is the honest
  behaviour.

- **LLM failure falls back, never goes silent.** If the LLM call fails or times
  out, the service builds a **templated message from the raw payload** and still
  forwards it. The alerting path must not break because the LLM had a blip. The
  LLM is used to *improve* alerts, not to gate them.

- **Async pipeline.** The endpoint only validates and enqueues (via
  `System.Threading.Channels`), returning `202 Accepted` immediately. A single
  `BackgroundService` consumer drains the channel and owns the rate limiter — one
  consumer means no lock contention and a single place for resilience logic.

- **Discord sink.** POSTs `{"content": "..."}` to the configured webhook, with
  content truncated to Discord's hard 2000-character limit.

- **Secrets** (Discord webhook, LLM key/base URL) come only from configuration
  (appsettings + environment variables + user-secrets) and are never hardcoded.
  Tests never touch the real network.

## What I'd do with more time

- **Authentication / authorization** on the inbound endpoint (API key or mTLS) so
  only trusted producers can raise alerts.
- **Persistence for audit** — record every received notification and every
  forward/drop decision to a store so the alert history is queryable.
- **Retry / backoff / circuit breaker** around the LLM and Discord calls (e.g.
  Polly), instead of the current log-and-drop for Discord failures.
- **Per-source rate limits** and priority lanes, so a noisy source can't crowd out
  a critical alert from another source under the global cap.
- **Observability**: export the existing `System.Diagnostics.Metrics` counters via
  OpenTelemetry (dropped/forwarded, LLM latency, fallback rate), plus structured
  tracing across the pipeline.
- **Backpressure / bounded channel** with an explicit shed policy if inbound
  volume ever needs to be bounded in memory.
```