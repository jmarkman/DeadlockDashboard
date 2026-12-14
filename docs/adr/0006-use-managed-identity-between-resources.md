# 0006. Use managed identity between Azure resources

- Status: Superseded by [ADR-0007](0007-use-user-assigned-managed-identity.md)
- Date: 2026-12-09

## Context and Problem Statement

The Function App needs access to the storage account (ADR-0003), Azure SQL (ADR-0004), and later Key Vault. Connection strings with passwords or account keys would have to be stored, rotated, and kept out of source control. How should the Function App authenticate to other Azure resources?

## Decision Drivers

- No secrets in settings, source control, or deployment templates
- Least-privilege access
- Minimal operational overhead

## Considered Options

1. System-assigned managed identity on the Function App
2. User-assigned managed identity
3. Connection strings / keys stored in app settings

## Decision Outcome

Chosen option: **Option 1, system-assigned managed identity** on the Function App, granted these permissions:

| Target | Permission |
|---|---|
| Storage account (host) | `Storage Blob Data Owner` (add queue/table roles only if a feature requires them) |
| Azure SQL database | Contained user `CREATE USER [<function-app-name>] FROM EXTERNAL PROVIDER;` with `db_datareader` and `db_datawriter` |
| Application Insights (optional) | `Monitoring Metrics Publisher`, if local authentication is turned off |
| Key Vault (future) | `Key Vault Secrets User` |

- **SQL connection string:** contains no password and uses `Authentication=Active Directory Default`.
- **Local development:** the same code uses `DefaultAzureCredential`, which signs in as the developer (Visual Studio / Azure CLI login). The developer's account needs matching roles, or local development uses Azurite and a local SQL instance.

### Consequences

- Good: No credentials to store or rotate; access is visible and revocable in Azure RBAC.
- Good: The identity is deleted automatically along with the Function App.
- Bad: Role assignments and the SQL contained user are extra setup steps, and role changes can take a few minutes to take effect.
- Bad: A system-assigned identity can't be shared or created before the app. If a second compute resource needs the same access, consider switching to a user-assigned identity.

## Pros and Cons of the Other Options

- **User-assigned identity:** reusable and can exist before the app, but it's an extra resource with no benefit while there's one Function App.
- **Connection strings / keys:** simplest to start with, but these are long-lived secrets that need rotation and risk leaking. Rejected.
