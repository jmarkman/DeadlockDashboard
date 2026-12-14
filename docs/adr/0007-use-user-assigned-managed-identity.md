# 0007. Use a user-assigned managed identity for the Function App

- Status: Accepted
- Date: 2026-12-12
- Supersedes: [ADR-0006](0006-use-managed-identity-between-resources.md)

## Context and Problem Statement

ADR-0006 chose a **system-assigned** managed identity so the Function App could reach storage, Azure SQL and (later) Key Vault without secrets. That decision was made on paper. Creating the Function App by hand in the Azure portal showed that a system-assigned identity doesn't fit how a Flex Consumption app is created:

- **Chicken-and-egg problem:** a system-assigned identity only exists *after* the Function App is created. A Flex Consumption app needs storage access *while* it is being created, both for host storage (`AzureWebJobsStorage`) and for deployment storage (the blob container that holds the deployed code package). Roles can't be granted to an identity that doesn't exist yet.
- **The workarounds reintroduce secrets or manual steps:** the app would either start with storage connection strings and switch later, or be created, then have the identity turned on, roles assigned, settings changed and the app restarted.
- **The portal's Flex Consumption wizard is built around a user-assigned identity:** it creates the identity first, assigns it storage roles, and then creates the app already using it.
- ADR-0006 dismissed a user-assigned identity as "an extra resource with no benefit while there's one Function App", overlooking that the identity has to exist *before* the app.

How should the Function App authenticate to other Azure resources, given how it's actually created?

## Decision Drivers

- No secrets in settings, source control or deployment templates, not even temporarily
- The app should work on its first start
- Least-privilege access
- Easy to delete and recreate resources while learning

## Considered Options

1. User-assigned managed identity, created by the Function App wizard
2. System-assigned managed identity (ADR-0006)
3. Connection strings / keys stored in app settings

## Decision Outcome

Chosen option: **Option 1, a user-assigned managed identity** created by the Function App wizard in the project's resource group and attached to the Function App. It has these permissions:

| Target | Permission |
|---|---|
| Storage account (host and deployment storage) | `Storage Blob Data Owner` (add queue/table roles only if a feature requires them) |
| Azure SQL database | Contained user `CREATE USER [<identity-name>] FROM EXTERNAL PROVIDER;` with `db_datareader` and `db_datawriter` |
| Application Insights (optional) | `Monitoring Metrics Publisher`, if local authentication is turned off |
| Key Vault (future) | `Key Vault Secrets User` |

Because an app can have several user-assigned identities, code must name this one by its **client ID**. The client ID isn't a secret and can live in app settings.

- **Storage:** the wizard sets `AzureWebJobsStorage__credential=managedidentity` and `AzureWebJobsStorage__clientId=<client-id>`.
- **SQL connection string (future):** contains no password and uses `Authentication=Active Directory Managed Identity; User Id=<client-id>`. Alternatively, set `AZURE_CLIENT_ID` and use `DefaultAzureCredential`.
- **Local development:** the same code uses `DefaultAzureCredential`, which signs in as the developer (Visual Studio / Azure CLI login). The developer's account needs matching roles, or local development uses Azurite and a local SQL instance (the Aspire AppHost default).

### Consequences

- Good: Works from the app's first start with no secrets, even temporarily.
- Good: No credentials to store or rotate; access is visible and revocable in Azure RBAC.
- Good: Role assignments and the SQL contained user survive if the Function App is deleted and recreated.
- Good: Deleting the resource group still removes the identity along with everything else.
- Bad: One more resource in the resource group.
- Bad: The client ID must be configured wherever the identity is used.
- Bad: Role changes can take a few minutes to take effect.

## Pros and Cons of the Other Options

- **System-assigned identity (ADR-0006):** no extra resource and deleted with the app, but it doesn't exist until the app does, so it can't be granted storage access during Flex Consumption creation. Recreating the app produces a new identity, so roles and the SQL user would have to be redone. Rejected.
- **Connection strings / keys:** simplest to start with, but these are long-lived secrets that need rotation and risk leaking. Rejected.
