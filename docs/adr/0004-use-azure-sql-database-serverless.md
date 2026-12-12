# 0004. Use Azure SQL Database serverless for stat history

- Status: Accepted
- Date: 2026-12-09

## Context and Problem Statement

The dashboard's value comes from history: win rate and KDA over time, per-hero stats, and rank progression for "rank up" posts. `deadlock-api.com` is a community service and may not keep or return all old data, so matches must be stored locally. What database should store them?

## Decision Drivers

- Relational data that is queried with aggregates (per hero, per patch, over time)
- Very low, bursty load: collector runs plus occasional visitors
- Near-zero cost
- Familiar tooling (SQL, EF Core / Dapper, SSMS)

## Considered Options

1. Azure SQL Database, serverless, using the free offer
2. Azure Cosmos DB (free tier)
3. Azure Table Storage

## Decision Outcome

Chosen option: **Option 1, Azure SQL Database serverless, free offer**, with these settings:

- **Free-offer exhaustion behaviour:** set to *auto-pause until next month* rather than continue billing, so cost stays at $0.
- **Authentication:** Microsoft Entra only (SQL authentication turned off). The Function App connects with its managed identity (ADR-0006).
- **Auto-pause:** enabled. The first query after a pause can take up to about a minute, so database access uses retries (e.g. EF Core `EnableRetryOnFailure`).
- **Idempotent writes:** match ID is the natural key, so re-running the collector never creates duplicates.
- **Raw payloads:** the original API JSON is kept alongside the parsed columns, so old matches can be re-processed when new stats are added.

Initial tables (to be refined in the domain language and schema):

| Table | Purpose |
|---|---|
| `Matches` | Match ID, start time (UTC), duration, game mode, patch/version |
| `PlayerMatchStats` | Hero, result, K/D/A, souls, damage, items |
| `MmrSnapshots` | Rank over time |
| `RankEvents` | Detected rank-ups/downs, for social posts |
| `Heroes`, `Items` | Cached names and images |
| `IngestionRuns` | Log of each collector run |

### Consequences

- Good: Full SQL for analytics queries; free within the offer limits.
- Good: Auto-pause means no charge while idle.
- Bad: Cold resumes add latency, which in-code API caching reduces (ADR-0002).
- Bad: Public anonymous endpoints could keep the database awake and use up the free vCore-seconds. Caching and a budget alert reduce this risk.

## Pros and Cons of the Other Options

- **Cosmos DB:** flexible schema suits raw JSON, but aggregate and time-series queries are awkward and costly in request units. Rejected.
- **Table Storage:** cheapest, but has no real querying or aggregation. Rejected.
