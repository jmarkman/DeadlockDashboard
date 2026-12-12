# 0005. Use Application Insights for monitoring

- Status: Accepted
- Date: 2026-12-09
- Updated: 2026-12-12 — switched from the Application Insights SDK to OpenTelemetry

## Context and Problem Statement

The collector runs unattended on a timer and calls a third-party API whose data format may change. Failures would quietly leave gaps in the stat history. How will problems be noticed and diagnosed?

## Decision Drivers

- Visibility into unattended timer runs
- Native integration with Azure Functions
- Cost must stay bounded
- Vendor-neutral instrumentation that also works locally (Aspire dashboard)

## Decision Outcome

Chosen option: **Application Insights, workspace-based, backed by a Log Analytics workspace**, with telemetry sent through **OpenTelemetry**:

- `host.json` sets `"telemetryMode": "OpenTelemetry"`, so the Functions host emits OpenTelemetry too.
- The worker uses `Microsoft.Azure.Functions.Worker.OpenTelemetry` (`UseFunctionsWorkerDefaults()`) with two exporters, each enabled only when its setting exists (see `src\Api\Program.cs`):
  - **Azure Monitor exporter** (`Azure.Monitor.OpenTelemetry.Exporter`): enabled by `APPLICATIONINSIGHTS_CONNECTION_STRING` in Azure.
  - **OTLP exporter**: enabled by `OTEL_EXPORTER_OTLP_ENDPOINT`, which Aspire sets locally.
- **Daily data cap** on the Log Analytics workspace to keep cost near $0. If volume grows, set the exporter's `SamplingRatio`; `host.json` sampling settings don't apply in OpenTelemetry mode.
- **Alert rule:** notify when `CollectMatches` fails, or doesn't succeed within an expected window.
- The collector logs a summary per run (matches fetched, inserted, skipped), which also goes to the `IngestionRuns` table (ADR-0004).

### Consequences

- Good: Traces, exceptions, dependency calls (SQL, `deadlock-api.com`) and live metrics with little setup.
- Good: Free data allowance covers this project's volume.
- Good: The same instrumentation feeds the Aspire dashboard locally and App Insights in Azure.
- Bad: Two resources (App Insights + Log Analytics workspace) to create.
- Bad: Some App Insights features (e.g., Live Metrics, certain portal views) are less complete with OpenTelemetry than with the classic SDK.
- Neutral: The Angular app can be added later with the App Insights JavaScript SDK for frontend telemetry.

### Alternatives Considered

- **`Microsoft.Azure.Functions.Worker.ApplicationInsights` (classic SDK):** the original choice. Rejected because it conflicts with `Microsoft.ApplicationInsights.WorkerService` 3.x (`TypeLoadException` for `ITelemetryInitializer`), and pinning to 2.x moves against Microsoft's OpenTelemetry direction.
