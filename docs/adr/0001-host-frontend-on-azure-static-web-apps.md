# 0001. Host the frontend on Azure Static Web Apps

- Status: Accepted
- Date: 2026-12-09

## Context and Problem Statement

The dashboard is an Angular single-page app that shows one player's Deadlock stats. It is public, has no login, and will later be the source for "rank up" social media posts. Where should the Angular app be hosted?

## Decision Drivers

- Low or zero monthly cost for a personal project
- The output is static files (HTML, JS, CSS) only; no server-side rendering
- Simple deployment from GitHub
- Room to grow (custom domain, same-origin API) without re-platforming

## Considered Options

1. Azure Static Web Apps (SWA), Free plan, calling the Function App directly
2. Azure Static Web Apps, Standard plan, with the Function App linked as its backend
3. Azure App Service
4. Static website hosting in Blob Storage

## Decision Outcome

Chosen option: **Option 1, SWA Free calling the Function App directly**.

The Angular app calls the Function App's own URL (`https://<func>.azurewebsites.net/api/...`). The API base URL is set in Angular's environment files, and the Function App's CORS settings allow the SWA domain.

SWA's built-in ("managed") Functions are **not** used. They support HTTP triggers only (no timer collector) and cannot use managed identity (see ADR-0002 and ADR-0006).

### Consequences

- Good: $0/month, global CDN, free TLS, and GitHub Actions deployment are all built in.
- Good: No server to patch or keep running.
- Bad: The frontend and API are on different domains, so CORS must be set up and kept in sync.
- Bad: The frontend and API are two separate deployments.

### Upgrade path

Moving to **Option 2 (SWA Standard, about $9/month)** routes `/api/*` to the linked Function App. That removes CORS and the API base URL setting. Consider it when a custom domain is added. Note that only one Function App can be linked per static web app, and linking doesn't work in pull request preview environments.

## Pros and Cons of the Other Options

- **App Service:** costs money even when idle and runs a server just to serve static files. Rejected.
- **Blob Storage static website:** cheap, but no built-in GitHub deployment, no route fallback for the SPA, and no path to a linked backend. Rejected.
