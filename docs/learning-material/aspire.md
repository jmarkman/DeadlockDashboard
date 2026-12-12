# .NET Aspire in this project

Aspire is a **local orchestrator**. `src\AppHost` is an ordinary console app: its code lists the pieces of the system and how they connect. Running it starts every piece, passes each one the addresses and connection strings it needs, and opens a dashboard with logs and traces. The Api and Web projects don't depend on the AppHost, and it isn't deployed; in this project it's for local development only.

## The AppHost, line by line (`src\AppHost\AppHost.cs`)

```csharp
var builder = DistributedApplication.CreateBuilder(args);
```

Starts describing the app. Each `Add…` call below registers a **resource**, which is something Aspire starts and manages. The name in quotes is the resource's ID.

```csharp
var storage = builder.AddAzureStorage("storage")
    .RunAsEmulator(azurite => azurite.WithLifetime(ContainerLifetime.Persistent));
```

Declares a storage account. Locally, `RunAsEmulator` runs **Azurite** in Docker instead of using a real Azure account. `Persistent` keeps the container running after the AppHost stops, so the next start is faster.

```csharp
var database = builder.AddSqlServer("sql")
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent)
    .AddDatabase("deadlockdb");
```

Runs a SQL Server container (`sql`) and creates a database in it (`deadlockdb`). `WithDataVolume` stores the data in a Docker volume, so it survives container restarts. Aspire generates the SA password and saves it in user secrets.

```csharp
var api = builder.AddAzureFunctionsProject("api", "../Api/DeadlockDashboard.Api.csproj")
    .WithHostStorage(storage)
    .WithReference(database)
    .WithExternalHttpEndpoints();
```

- `AddAzureFunctionsProject` builds the Functions project and runs it with the Functions host (this is why Core Tools is required). The path is relative to the AppHost folder.
- `WithHostStorage(storage)` sets `AzureWebJobsStorage` to point at Azurite. Aspire's setting overrides the value in `local.settings.json`.
- `WithReference(database)` passes the database's connection string as the environment variable `ConnectionStrings__deadlockdb`. In .NET it's read with `builder.Configuration.GetConnectionString("deadlockdb")`. **No code reads it yet**; it's ready for when EF Core or Dapper is added.
- `WithExternalHttpEndpoints` makes the API reachable from outside, so its link appears in the dashboard. It only matters for Aspire deployments, which this project doesn't use.

```csharp
builder.AddViteApp("web", "../Web", runScriptName: "start")
    .WithReference(api)
    .WaitFor(api)
    .WithExternalHttpEndpoints();
```

- `AddViteApp` runs `npm run start` (that is, `ng serve`) in `src\Web`. Angular's dev server is built on Vite. Aspire picks a port and passes it to the dev server.
- `WithReference(api)` passes the API's address to Angular as the environment variables `API_HTTP` and `API_HTTPS`.
- `WaitFor(api)` holds off starting Angular until the API reports healthy.

```csharp
builder.Build().Run();
```

Starts everything and serves the dashboard.

## How each project picks up those values

Aspire only sets environment variables. Each project chooses whether to read them, which is why every project also runs without Aspire.

**`src\Web\proxy.conf.js`** (registered as `proxyConfig` in `angular.json`)

Angular code calls `/api/...` on its own origin. The dev server forwards those requests to `API_HTTPS`/`API_HTTP` under Aspire, or to `http://localhost:7008` (the Functions project's launch port) when they aren't set. This avoids CORS locally.

**`src\Api\Program.cs`**

- Aspire sets `OTEL_EXPORTER_OTLP_ENDPOINT` to the dashboard's address. When it's present, `UseOtlpExporter()` sends logs, traces and metrics to the dashboard.
- In Azure, `APPLICATIONINSIGHTS_CONNECTION_STRING` turns on the Azure Monitor exporter instead.
- Both exporters are conditional, so plain `func start` runs without either.

## Project files

- **`DeadlockDashboard.AppHost.csproj`** uses the normal `Microsoft.NET.Sdk` with these packages:
  - `Aspire.Hosting.AppHost` and `Aspire.Hosting.Dotnet`: the core
  - `.Azure.Functions`, `.Azure.Storage`, `.SqlServer`, `.JavaScript`: one integration package per resource type
- The project was first created with the older `Aspire.AppHost.Sdk` style. That's obsolete in Aspire 17 (warning ASPIRE012), so the Api is registered **by path** instead, with no `ProjectReference` and no generated `Projects.*` types.
- **`Properties\launchSettings.json`** gives the dashboard fixed ports (17180/15180) plus the endpoints that receive telemetry (21180/19180).

## Wiring Aspire into future projects

> **Caveat:** the Visual Studio menu names below are from earlier Aspire tooling and may be worded slightly differently in VS 2026.

### Prerequisites (once per machine)

- **Visual Studio Installer:** the **ASP.NET and web development** workload, which includes the Aspire tooling. If the Aspire project templates are missing, install them with `dotnet new install Aspire.ProjectTemplates`.
- **Aspire CLI** (from [get.aspire.dev](https://get.aspire.dev)): Aspire 17 needs it to run the AppHost, even when it's started with F5.
- **Docker Desktop** (or Podman), running, for any container-based resources.

### Option A: start a new solution with Aspire

1. **File → New → Project** and search for "Aspire". Choose a template:
   - **Aspire Empty App:** just an AppHost and a ServiceDefaults project.
   - **Aspire Starter App:** a sample API and web frontend already connected.
2. The template sets the AppHost as the startup project. Press **F5** and the dashboard opens.

### Option B: add Aspire to an existing solution (what this repo needed)

1. **Right-click a project → Add → .NET Aspire Orchestrator Support.**
   - It creates `*.AppHost` and `*.ServiceDefaults` projects.
   - It registers the clicked project in `AppHost.cs`, adds `builder.AddServiceDefaults()` to that project's `Program.cs`, and sets the AppHost as the startup project.
   - Repeat for each additional .NET project.
2. **Alternatively:** right-click the solution → **Add → New Project → Aspire App Host** (and **Aspire Service Defaults** if needed), then register projects in code.

**Watch for this:** the generated code may use the older `AddProject<Projects.X>()` style with a `ProjectReference`. In Aspire 17, that produces warning ASPIRE012. If it appears, change the SDK line in the `.csproj` as this repo does and switch to `AddDotnetProject("name", "path")`.

### Adding integrations (Postgres, Redis, Functions, JavaScript, …)

- **Right-click the AppHost → Add → .NET Aspire package…** opens the NuGet Package Manager already filtered to Aspire hosting packages. If that menu item doesn't exist, use **Manage NuGet Packages** and search for `Aspire.Hosting.`.
- Keep every `Aspire.*` package on the **same version**. Mixing versions causes build or runtime errors.
- The CLI equivalent is `aspire add <name>`.

### Modeling and connecting resources (code; there's no designer for this)

1. Register backing services first (databases, caches, storage), then the apps (`AddDotnetProject`, `AddAzureFunctionsProject`, `AddViteApp`, …).
2. Connect them with `.WithReference(x)` (passes connection info) and `.WaitFor(x)` (controls startup order).
3. Each app reads the values with normal configuration: `GetConnectionString("name")` in .NET, `process.env.X` in JavaScript. Keep a fallback so the app still runs outside Aspire.
4. For ASP.NET projects, `builder.AddServiceDefaults()` adds telemetry, health checks, retries and service discovery. For Functions, set up OpenTelemetry directly, as `src\Api\Program.cs` does.

### Running and debugging in Visual Studio

- **F5 on the AppHost** starts all resources. The debugger attaches to every .NET project automatically, so breakpoints in the Api work without extra setup.
- **Angular isn't debugged automatically.** Use the browser's dev tools, or attach VS/VS Code to the browser.
- For a single project, set it as the startup project, or use **Configure Startup Projects** to choose several. This bypasses Aspire, which is why the fallbacks in step 3 matter.
- The dashboard's **Resources** page shows each resource's status, its environment variables, and buttons to restart it. The **Console**, **Structured logs** and **Traces** pages replace switching between several output windows.

## Try it

Start Docker and run `aspire run`. The dashboard's **Resources** page lists each resource and the environment variables it received; that's the easiest place to check how the values flow.
