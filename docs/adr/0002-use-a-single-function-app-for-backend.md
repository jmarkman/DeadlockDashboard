# 0002. Use a single Function App for the collector and read API

- Status: Accepted
- Date: 2026-12-09

## Context and Problem Statement

The backend has two jobs:

1. **Collector:** regularly fetches new matches and rank data from `deadlock-api.com` for one configured Steam account, and saves them.
2. **Read API:** a few public, read-only HTTP endpoints that the dashboard calls.

The dashboard must not call `deadlock-api.com` on every page load. That would be slow, hit rate limits, and build no history. What should host these two jobs?

## Decision Drivers

- Near-zero cost when idle
- Scheduled background work is needed (the collector)
- A small API surface: a handful of GET endpoints
- Shared data access and domain logic between both jobs

## Considered Options

1. One Azure Function App holding both timer-triggered and HTTP-triggered functions
2. A Function App for the collector plus an ASP.NET Core Minimal API on App Service for reads
3. SWA built-in Functions for reads plus a separate Function App for the collector

## Decision Outcome

Chosen option: **Option 1, a single Function App** with these settings:

- **Hosting plan:** Flex Consumption. It is the current pay-per-use plan; the older Linux Consumption plan is being retired.
- **Runtime:** .NET 10 (`net10.0`), isolated worker model, with the ASP.NET Core integration (`ConfigureFunctionsWebApplication()`). HTTP functions use `HttpRequest` and `IActionResult`. The in-process model and .NET Framework are not used.
- **One trigger per function.** The app holds many functions, for example:
  - `CollectMatches`: `[TimerTrigger]`, every 30–60 minutes
  - `GetRecentMatches`, `GetMatch`, `GetHeroStats`, `GetRankHistory`: `[HttpTrigger]`, GET, `AuthorizationLevel.Anonymous`
  - `RunCollectorNow`: `[HttpTrigger]`, POST, `AuthorizationLevel.Function` (admin, needs a function key)
- **Thin functions.** Logic lives in services registered for dependency injection in `Program.cs`. For example, the timer and the "run now" endpoint both call the same ingestion service.
- **Cost controls:** set the Flex Consumption *maximum instance count* low, and create a Cost Management *budget alert*.

### Consequences

- Good: One deployment and one codebase for all backend logic.
- Good: Timer triggers are built in, with no need for "Always On" or a `BackgroundService`.
- Good: About $0/month at this traffic level.
- Bad: Anonymous endpoints are publicly reachable. They must be read-only, and responses should be cached in code (in-memory cache plus `Cache-Control` headers) so visitors don't keep waking the serverless database (ADR-0004).
- Bad: Cold starts on the first request after an idle period.
- Neutral: Timer triggers need a storage account (ADR-0003) and the `Microsoft.Azure.Functions.Worker.Extensions.Timer` NuGet package.

## Pros and Cons of the Other Options

- **Minimal API on App Service:** a familiar programming model, but costs about $13+/month to stay always-on for the collector. It's overkill for a few endpoints. The services can be moved there later unchanged if the API grows.
- **SWA built-in Functions + separate collector:** splits data access across two apps, supports HTTP triggers only, and can't use managed identity. Rejected.
