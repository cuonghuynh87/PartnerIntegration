# Partner Integration BFF

A **.NET 8 Backend-for-Frontend (BFF)** microservice that ingests transaction data from
third-party partners, validates it, enriches it by verifying the partner against an
external API, and reliably queues it to a message broker for downstream legacy processing.

> Built for the "Partner Integration BFF" coding exercise. The emphasis is on
> **architecture, clean code, resilience, and testing strategy** — not just a working script.

---

## Table of contents

1. [Architecture & design choices](#architecture--design-choices)
2. [Request flow](#request-flow)
3. [Project structure](#project-structure)
4. [Running the project](#running-the-project)
5. [Running the tests](#running-the-tests)
6. [API reference](#api-reference)
7. [Resilience strategy](#resilience-strategy)
8. [Messaging](#messaging)
9. [Security](#security)
10. [Error handling](#error-handling)
11. [Trade-offs & what I'd add next](#trade-offs--what-id-add-next)

---

## Architecture & design choices

The service is a thin, well-layered ASP.NET Core Web API. Each responsibility sits behind
an interface so the pipeline is fully unit-testable without external infrastructure.

| Concern | Component | Notes |
|---|---|---|
| HTTP ingestion | `PartnerTransactionsController` | Single `POST` endpoint; orchestrates validate → verify → publish. |
| Validation | `PartnerTransactionValidator` (FluentValidation) | Declarative rules, easy to unit-test and extend. |
| External enrichment | `IPartnerVerificationService` → `PartnerVerificationService` | Typed `HttpClient`; resilience applied at the DI/handler level. |
| Mock upstream | `MockPartnerVerificationController` | In-solution dummy API that fails ~30% of the time. |
| Messaging | `IMessagePublisher` → `RabbitMqMessagePublisher` / `InMemoryMessagePublisher` | Broker abstracted; in-memory impl for tests/local runs. |
| Cross-cutting errors | `GlobalExceptionHandler` (`IExceptionHandler`) | Consistent RFC-7807 ProblemDetails responses. |
| Security | JWT bearer authentication | Endpoint decorated with `[Authorize]`. |

**Key principles applied**

- **Dependency inversion everywhere** — controllers depend on interfaces, not concretes,
  so every collaborator can be mocked or swapped.
- **Resilience as configuration, not code** — retries/timeouts/circuit-breaking are attached
  to the `HttpClient` via `Microsoft.Extensions.Http.Resilience` (Polly v8 under the hood),
  keeping the service class clean.
- **Fail fast, fail consistent** — validation short-circuits before any external call;
  all unhandled failures funnel through one exception handler.
- **Testability first** — a `UseInMemory` switch lets the whole happy path run with no
  broker, and `public partial class Program` enables `WebApplicationFactory` integration tests.

---

## Request flow

```
Partner ──POST /api/v1/partner/transactions──▶  PartnerTransactionsController
                                                     │
                                    1. FluentValidation (amount>0, currency, required)
                                                     │  invalid ─▶ 400 ProblemDetails
                                                     ▼
                                    2. IPartnerVerificationService.VerifyPartnerAsync
                                          (resilient HttpClient: retry + timeout + breaker)
                                          └─▶ MockPartnerVerificationController (~30% TimeoutException)
                                                     │  not verified ─▶ 422
                                                     │  timed out (retries exhausted) ─▶ 504
                                                     ▼
                                    3. IMessagePublisher.PublishAsync ─▶ RabbitMQ (durable queue)
                                                     │
                                                     ▼
                                              202 Accepted
```

---

## Project structure

```
PartnerIntegration/
├─ PartnerIntegration.sln
├─ docker-compose.yml                 # API + RabbitMQ
├─ requests.http                      # sample requests
├─ README.md
├─ src/PartnerIntegration.Bff/
│  ├─ Program.cs                      # composition root / DI wiring
│  ├─ Controllers/
│  │  ├─ PartnerTransactionsController.cs
│  │  └─ MockPartnerVerificationController.cs
│  ├─ Models/                         # request/response records
│  ├─ Validation/PartnerTransactionValidator.cs
│  ├─ Services/                       # verification client + interface
│  ├─ Messaging/                      # IMessagePublisher + RabbitMQ / in-memory
│  ├─ Infrastructure/GlobalExceptionHandler.cs
│  ├─ Configuration/RabbitMqOptions.cs
│  └─ Dockerfile
└─ tests/PartnerIntegration.Bff.Tests/
   ├─ Validation/PartnerTransactionValidatorTests.cs
   ├─ Services/PartnerVerificationServiceTests.cs
   ├─ Services/PartnerVerificationServiceResilienceTests.cs
   ├─ Services/PartnerTransactionsControllerTests.cs
   └─ Messaging/InMemoryMessagePublisherTests.cs
```

---

## Running the project

### Option A — Docker (recommended, includes the broker)

Spins up both the API and RabbitMQ:

```bash
docker compose up --build
```

- API / Swagger:            http://localhost:8080/swagger
- RabbitMQ management UI:    http://localhost:15672  (guest / guest)

### Option B — Local dev without a broker

The `Development` profile sets `RabbitMq:UseInMemory = true`, so no broker is required:

```bash
dotnet run --project src/PartnerIntegration.Bff
```

Then open http://localhost:8080/swagger. Published messages are logged to the console.

> The mock verification API is hosted **inside the same service**, so
> `PartnerVerification:BaseAddress` points back at the app's own URL.

---

## Running the tests

```bash
dotnet test
```

With coverage (via coverlet, already referenced):

```bash
dotnet test --collect:"XPlat Code Coverage"
```

The suite covers:

- **Validation** — amount, currency (incl. case-insensitivity), required fields, timestamp bounds.
- **Resilience/retry** — a flaky handler that throws `TimeoutException` N times proves the
  pipeline retries and eventually succeeds, and that failures surface once the budget is spent.
- **Verification client** — success parsing, non-success status, empty-body handling.
- **Controller orchestration** — 202 accepted + publish once, 400 on invalid payload (no publish),
  422 for unverified partners, and timeout propagation.
- **Messaging** — in-memory publisher captures the serialized payload and honours cancellation.

---

## API reference

### `POST /api/v1/partner/transactions`  *(requires bearer token)*

Request body:

```json
{
  "partnerId": "P-1001",
  "transactionReference": "TXN-99823",
  "amount": 250.00,
  "currency": "USD",
  "timestamp": "2024-05-10T14:30:00Z"
}
```

| Status | Meaning |
|---|---|
| `202 Accepted` | Valid, partner verified, message queued. |
| `400 Bad Request` | Payload failed validation (RFC-7807 `ValidationProblemDetails`). |
| `401 Unauthorized` | Missing/invalid bearer token. |
| `422 Unprocessable Entity` | Partner known but not verified/active. |
| `502 Bad Gateway` | Verification service returned an unusable response. |
| `504 Gateway Timeout` | Verification timed out after all retries. |

### `GET /api/v1/mock/partner-verification/{partnerId}`

The in-solution dummy upstream. Throws `TimeoutException` ~30% of calls, otherwise returns
`{ isVerified: true, status: "Active" }`.

---

## Resilience strategy

Configured in `Program.cs` via `AddStandardResilienceHandler` (Polly v8):

- **Retry** — 3 attempts, exponential backoff **with jitter**, starting at 200 ms.
- **Per-attempt timeout** — 5 s, so a hung attempt is abandoned and retried.
- **Total request timeout** — 25 s ceiling across all attempts.
- **Circuit breaker** — the standard handler opens the circuit under sustained failure to
  avoid hammering a struggling upstream.

Because the mock API throws `TimeoutException` ~30% of the time, transient failures are
transparently retried; the caller's request only fails (as `504`) if every attempt times out.

---

## Messaging

`IMessagePublisher` abstracts the broker so the domain flow never depends on RabbitMQ directly.

- **`RabbitMqMessagePublisher`** — declares a **durable** queue and publishes **persistent**
  JSON messages (at-least-once delivery). Connection/channel are created lazily and reused.
- **`InMemoryMessagePublisher`** — used when `RabbitMq:UseInMemory=true` (tests + no-broker dev),
  capturing messages in a `ConcurrentQueue` for assertions.

Swapping to Azure Service Bus / Kafka later means adding one class and a config toggle.

---

## Security

The endpoint is protected with **JWT bearer authentication** (`[Authorize]`), validated
against issuer, audience, lifetime, and a symmetric signing key (from configuration —
in production this would come from a secret store / identity provider, not `appsettings`).
Swagger is wired with a bearer scheme so you can paste a token and try requests.

**Minting a dev token** — for convenience there is a **Development-only** endpoint
`POST /api/v1/dev/token` that returns a valid signed JWT (it returns `404` in any other
environment). Grab the `access_token` and pass it as `Authorization: Bearer <token>`.
In a real deployment this endpoint would not exist; tokens would be issued by an API
gateway / OAuth2 client-credentials flow for machine-to-machine partner access, ideally
combined with mTLS and per-partner rate limiting.

---

## Error handling

A single `GlobalExceptionHandler` (the .NET 8 `IExceptionHandler`) converts exceptions into
consistent **RFC-7807 ProblemDetails** responses and maps well-known exceptions to sensible
status codes (`TimeoutException → 504`, `PartnerVerificationException → 502`, else `500`).
Internal exception details are only surfaced outside of Production, and every response carries
a `traceId` for correlation.

---

## Trade-offs & what I'd add next

- **Idempotency** — persist `transactionReference` (e.g. Redis/DB) to make retried partner
  submissions safe. Left out to keep scope to ~2–3 hours.
- **Outbox pattern** — for stronger delivery guarantees, write to an outbox in the same
  transaction as any state change and relay to the broker asynchronously.
- **Observability** — OpenTelemetry traces/metrics around the verification call and publish.
- **Contract tests** for the partner verification API once its real schema is known.
