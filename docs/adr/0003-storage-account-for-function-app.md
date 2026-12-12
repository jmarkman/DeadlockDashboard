# 0003. Provision a storage account for the Function App

- Status: Accepted
- Date: 2026-12-09

## Context and Problem Statement

Azure Functions requires a storage account. The Functions host uses it for:

- **Timer trigger locks:** so only one copy of the collector runs at a time, even if the app is scaled out
- **Host keys and internal state**
- **Flex Consumption deployment packages:** stored in a blob container

How should this storage be provided?

## Decision Drivers

- It's required; this decision is about *how*, not *whether*
- No connection strings or account keys stored in settings
- Same behaviour in local development

## Decision Outcome

Chosen option: **a dedicated general-purpose v2 storage account** in the same resource group and region as the Function App, with these settings:

- **Redundancy:** locally redundant storage (LRS). This data is disposable host state, not user data.
- **Access:** identity-based. Use `AzureWebJobsStorage__accountName` instead of a connection string, and grant the Function App's managed identity the required roles (ADR-0006). Turn off shared key access when practical.
- **Purpose:** for the Functions host only. Stat history belongs in Azure SQL (ADR-0004), not in this account.
- **Local development:** use Azurite (`"AzureWebJobsStorage": "UseDevelopmentStorage=true"` in `local.settings.json`). Timer triggers won't run locally without it.

### Consequences

- Good: Costs pennies per month.
- Good: No storage keys to rotate or leak.
- Bad: One more resource to create and assign roles on.
- Neutral: Could later hold other blob data (e.g. generated "rank up" images), but that should be a separate decision.
