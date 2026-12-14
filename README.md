# Deadlock Dashboard

A public dashboard for some of my player stats in the multiplayer shooter [Deadlock](https://store.steampowered.com/app/1422450/Deadlock/) by Valve Corporation, using data from [deadlock-api.com](https://api.deadlock-api.com/docs).

## AI Disclosure

In order to keep up with the changing landscape of software development, I'll be leveraging Github Copilot to support development of this application. As I'm new to orchestrating an application with Aspire and spinning up services on my own dime, be aware that:

- some code in this repository will be AI generated
- I will be using a LLM as a research tool for aggregating data from various sources of documentation and as a "tutor" to figure out how things connect

As the LLM generates code, I'll make decisions about whether or not to rewrite it according to my style preferences. I will be building out the `.github` folder to contain rules files.

As the LLM generates written word, I'll be *heavily* reviewing what it spits out.

## Content

| Path | What it is |
|---|---|
| `src/Web` | Angular frontend |
| `src/Api` | Azure Functions backend |
| `src/AppHost` | .NET Aspire |
| `external/openapi-clients` | Git submodule: the [deadlock-api C# client](https://github.com/deadlock-api/openapi-clients) used by `src/Api` |
| `docs/adr` | Architecture decision records - why some design choices were made and/or avoided |
| `docs/learning-material` | Things I've had to look up over the course of this project |

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js LTS](https://nodejs.org/)
- [Azure Functions Core Tools v4](https://learn.microsoft.com/azure/azure-functions/functions-run-local) (`winget install Microsoft.Azure.FunctionsCoreTools`)
- [Aspire CLI](https://get.aspire.dev)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)

## Getting the code

The API depends on the deadlock-api client, which is included as a git submodule, so clone with submodules:

```powershell
git clone --recurse-submodules https://github.com/jmarkman/DeadlockDashboard.git
```

If you already cloned without submodules, fetch them with:

```powershell
git submodule update --init
```

To move to a newer version of the client, update the submodule, rebuild, and commit the new pointer:

```powershell
git submodule update --remote external/openapi-clients
dotnet build src/Api
git add external/openapi-clients
git commit -m "Update deadlock-api client"
```

## Run everything together (recommended)

Set `DeadlockDashboard.AppHost` as the startup project in Visual Studio and press F5 to run the project.

If you feel more comfortable in the terminal, you can run everything with

```powershell
aspire run
```

Either option you choose will start:

| Resource | Purpose |
|---|---|
| `storage` | Azurite container (Functions host storage) |
| `sql` / `deadlockdb` | SQL Server container, with data kept in a Docker volume |
| `api` | Functions host |
| `web` | Angular dev server; `/api` is proxied to `api` |

## Run the frontend or backend on its own

**Backend:**

```powershell
Copy-Item src/Api/local.settings.sample.json src/Api/local.settings.json   # first time only
# Start Azurite yourself (VS Code extension, `npx azurite`, or Visual Studio does it automatically)
cd src/Api; func start --port 7008
```

**Frontend:**

```powershell
cd src/Web; npm install; npm start
```

The dev server proxies `/api` to `http://localhost:7008` (see `src/Web/proxy.conf.js`), so start the backend too if the page needs data.
