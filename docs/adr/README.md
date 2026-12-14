# Architecture Decision Records

Decisions use the [MADR](https://adr.github.io/madr/) format, one decision per file.
Records are never deleted; a reversed decision is marked `Superseded by ADR-NNNN`.

| ADR | Title | Status |
|---|---|---|
| [0001](0001-host-frontend-on-azure-static-web-apps.md) | Host the frontend on Azure Static Web Apps | Accepted |
| [0002](0002-use-a-single-function-app-for-backend.md) | Use a single Function App for the collector and read API | Accepted |
| [0003](0003-storage-account-for-function-app.md) | Provision a storage account for the Function App | Accepted |
| [0004](0004-use-azure-sql-database-serverless.md) | Use Azure SQL Database serverless for stat history | Accepted |
| [0005](0005-use-application-insights-for-monitoring.md) | Use Application Insights for monitoring | Accepted |
| [0006](0006-use-managed-identity-between-resources.md) | Use managed identity between Azure resources | Superseded by ADR-0007 |
| [0007](0007-use-user-assigned-managed-identity.md) | Use a user-assigned managed identity for the Function App | Accepted |
| [0008](0008-consume-deadlock-api-client-as-git-submodule.md) | Use the official deadlock-api C# client as a git submodule | Accepted |

## Deferred decisions (not yet recorded)

- Secret storage: Azure Key Vault, once a Deadlock API key is obtained
- Centralised configuration: Azure App Configuration
- Edge caching / rate limiting: Azure Front Door
