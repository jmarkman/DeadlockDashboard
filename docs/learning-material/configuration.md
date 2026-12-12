# Settings and Configuration

A question-and-answer walkthrough of how settings flow through this project: the Functions API, Aspire, Azure, and the Angular SPA.

---

## Q: Why do "real" values go in `local.settings.json` and not `local.settings.sample.json`?

The Functions host only reads `local.settings.json`. The sample file is ignored at runtime.

| File | Committed? | Purpose |
|---|---|---|
| `local.settings.sample.json` | Yes | A template listing every setting the app needs, with placeholder or safe values. |
| `local.settings.json` | No (gitignored) | Your actual values. Each developer copies the sample and fills it in. |

The Steam account ID is public, so it *could* go in the sample. An API key couldn't. The rule is simple: real values never go in a committed file.

---

## Q: Even with Aspire, do I still provide settings to the Function App through dependency injection as usual?

Yes. Aspire doesn't replace .NET configuration. It just sets **environment variables** on the processes it launches, and .NET reads those like any other source. The same code works in every environment:

```csharp
// Program.cs
builder.Services.AddOptions<DeadlockOptions>()
    .BindConfiguration("Deadlock")
    .ValidateDataAnnotations()
    .ValidateOnStart();

public sealed class DeadlockOptions
{
    [Required] public string SteamAccountId { get; init; } = "";
    public string? ApiKey { get; init; }
}
```

Functions then take `IOptions<DeadlockOptions>` in their constructor. Where the values come from depends on how you run the app:

| Run mode | Source |
|---|---|
| F5 or `func start` (no Aspire) | `local.settings.json` → `"Deadlock__SteamAccountId": "..."` |
| Aspire | AppHost: `builder.AddParameter("steamId")` plus `.WithEnvironment("Deadlock__SteamAccountId", steamId)` on the API resource. The value lives in the AppHost's user secrets (`Parameters:steamId`), and `secret: true` masks it in the dashboard. |
| Azure | Function App → Environment variables → `Deadlock__SteamAccountId` |

Use `__` (double underscore) as the section separator. The `:` separator isn't allowed in environment variable names on Linux, which Flex Consumption runs on. See [How `__` maps to sections](#environment-variables-and-__) below.

---

## Q: What about the Angular SPA?

The SPA runs in the visitor's browser, so **everything in it is public**. It should never hold secrets, and it doesn't need the Steam ID because the API already knows it. The only real setting is *where the API lives*:

- **Locally:** call relative `/api/...`; `proxy.conf.js` forwards it to the Functions app. Nothing to configure.
- **In Azure (SWA Free):** the Function App is on a different domain, so the SPA needs a base URL. Two choices:
  1. **Build-time:** `src/environments/environment.ts` and `environment.prod.ts` swapped in by `fileReplacements` in `angular.json`. Simple; the URL is baked in at build time.
  2. **Runtime:** fetch `/config.json` at startup with `provideAppInitializer`. One build can deploy anywhere, but it adds more moving parts.

For a single production environment, option 1 is enough. If the project later moves to SWA Standard with a linked backend, `/api` works in Azure too and the setting disappears.

---

## Q: So every time I add a setting to `local.settings.json`, I need to add it to `local.settings.sample.json` with an empty, mock, or default value?

Yes. It's a manual habit, and nothing enforces it. A few things make it easier to live with:

- **Only list settings a developer must supply.** If a setting has a sensible default, put the default in code (for example `public int PageSize { get; init; } = 20;`) and leave it out of both files.
- **Use obvious placeholders** like `"Deadlock__SteamAccountId": "<your-steam-account-id>"`, so a missed value fails loudly instead of quietly using something wrong.
- **Rely on `ValidateOnStart()`.** If someone's `local.settings.json` is missing a required value, the app fails at startup with a clear error naming the missing setting, rather than failing later mid-run.
- **Under Aspire you mostly skip this file.** Values come from AppHost parameters, and Aspire prompts in its dashboard for any parameter that has no value. The sample file mainly matters for running the Functions project on its own (F5 or `func start`).
- **Optional:** a small check script, run in CI or a pre-commit hook, that compares the keys in both files. Probably overkill for a one-person project.

In short: add the key to the sample whenever you add a *required* setting, and let startup validation catch anything you forget.

---

## Q: I'm used to loading an `appsettings.json` file. What is `BindConfiguration` actually binding to? What does "Deadlock" point to in `local.settings.json`, and in Azure?

### `IConfiguration` is one flat dictionary

In .NET, `IConfiguration` is **one flat key/value dictionary** built from several sources (JSON files, environment variables, user secrets, and so on). Keys are paths separated by `:`, and later sources override earlier ones.

Nested JSON in `appsettings.json` gets flattened into that dictionary:

```json
{ "Deadlock": { "SteamAccountId": "123", "ApiKey": "abc" } }
```

becomes

```
Deadlock:SteamAccountId = 123
Deadlock:ApiKey         = abc
```

`BindConfiguration("Deadlock")` takes every key that starts with `Deadlock:` and maps the rest of the key onto a property of `DeadlockOptions`, ignoring case. `"Deadlock"` is a *section name*, not a file. Any source can contribute keys to that section.

### Environment variables and `__`

`:` isn't allowed in Linux environment variable names, so the environment-variable source turns `__` into `:`:

```
Deadlock__SteamAccountId=123  →  Deadlock:SteamAccountId = 123
```

Arrays use indexes: `Deadlock__Heroes__0`, `Deadlock__Heroes__1`.

### In `local.settings.json`

The `Values` block must be **flat strings**; nesting isn't allowed. The Functions host turns each entry into an environment variable for the worker, which the environment-variable source then reads:

```json
{
  "IsEncrypted": false,
  "Values": {
    "AzureWebJobsStorage": "UseDevelopmentStorage=true",
    "FUNCTIONS_WORKER_RUNTIME": "dotnet-isolated",
    "Deadlock__SteamAccountId": "123"
  }
}
```

### In Azure

Function App app settings are also environment variables. Add a setting named `Deadlock__SteamAccountId`; it's the same name, and no code changes are needed.

### Can I still use `appsettings.json`?

Yes. `FunctionsApplication.CreateBuilder` applies the standard .NET host defaults, which load these sources in order (later ones win):

1. `appsettings.json`
2. `appsettings.{Environment}.json`
3. User secrets (Development environment only)
4. Environment variables (including `local.settings.json` values and Azure app settings)
5. Command-line arguments

The file isn't copied to the build output by default. Add this to `DeadlockDashboard.Api.csproj`:

```xml
<ItemGroup>
  <None Update="appsettings.json" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

It's handy for committed, non-secret defaults (for example `Deadlock:BaseUrl`). Machine-specific values and secrets still go in `local.settings.json` or Azure app settings, and those override the JSON file.

---

## Summary

| Where | Format | Committed? | Holds |
|---|---|---|---|
| `appsettings.json` (optional) | Nested JSON | Yes | Non-secret defaults |
| `local.settings.sample.json` | Flat `Values`, `__` separators | Yes | Template with placeholders |
| `local.settings.json` | Flat `Values`, `__` separators | No | Your local values |
| AppHost user secrets | `Parameters:<name>` | No (stored outside the repo) | Values Aspire injects as environment variables |
| Azure app settings | `Section__Key` | No (lives in Azure) | Production values |
| Angular `environment*.ts` | TypeScript | Yes | Public values only (for example, the API base URL) |
