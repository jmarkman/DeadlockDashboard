# Deploying to Azure Static Web Apps

A question-and-answer walkthrough of how the repository relates to Azure Static Web Apps (SWA) and the choices on the SWA creation screen.

---

## Q: Can everything here live in one GitHub repo, not just the Angular app that SWA will host?

Yes, the whole project can live in one GitHub repo. SWA doesn't need a repo of its own; when you connect it to GitHub, you point it at a folder inside the repo.

How it fits together:

- **SWA:** the portal generates a GitHub Actions workflow file. Set:
  - `app_location: "src/Web"`
  - `output_location: "dist/deadlock-dashboard/browser"`
  - `api_location: ""`. It's empty because the API is a separate Function App, not an SWA-managed one.
- **Function App:** gets its own workflow (or is published from Visual Studio at first).
- **Path filters:** add `paths: ['src/Web/**']` to the SWA workflow and `paths: ['src/Api/**']` to the API workflow, so each deploys only when its own code changes.
- **Docs, ADRs and the AppHost** sit alongside the code and aren't deployed.

**Public or private:** a public repo is fine, since a review of the files found nothing sensitive. The SWA deployment credentials and the Function App credentials go in GitHub Actions secrets or OIDC, never in files.

---

## Q: When creating an SWA resource, `output_location` is optional and Azure pre-fills it with `angular.json#$.projects[*].architect.build.options.outputPath`. Is that enough, or should it be replaced with `dist/deadlock-dashboard/browser`? If so, why?

Replace it with `dist/deadlock-dashboard/browser`. The pre-filled value won't point to the right folder for this project, for two reasons:

1. **It reads a setting this project doesn't have.** The value is a pointer to `outputPath` in `angular.json`. The project's `build.options` doesn't set `outputPath`, because Angular 22 just uses the default `dist/<project-name>`. So there's nothing for the pointer to read.

2. **Even if `outputPath` were set, it would point one folder too high.** Older Angular versions put the built site directly in `outputPath`. Angular 17 and later (the `@angular/build:application` builder) put the deployable files in a `browser` subfolder:

   ```
   dist/deadlock-dashboard/
   ├── 3rdpartylicenses.txt
   └── browser/        ← index.html, JS, CSS
   ```

   SWA needs `index.html` at the top of whatever folder you upload. If you point it at `dist/deadlock-dashboard`, the deploy step either fails because it can't find `index.html`, or it succeeds but serves a 404.

Note that `output_location` is **relative to `app_location`**. With `app_location: "src/Web"`, the value is `dist/deadlock-dashboard/browser`, not a path starting at the repo root.

---

## Q: What's the difference between "Deployment token" and "GitHub Identity" in SWA's deployment configuration?

Both settings control how the GitHub Actions workflow proves to Azure that it's allowed to deploy. The difference is whether a stored secret is involved.

| | Deployment token | GitHub identity (OIDC) |
|---|---|---|
| How it works | Azure generates a long-lived token. It's saved as a repo secret (`AZURE_STATIC_WEB_APPS_API_TOKEN_...`), and the workflow sends it on every deploy. | The workflow asks GitHub for a short-lived signed token (`id-token: write` permission). Azure accepts it only if it comes from the repo linked to this SWA. |
| Stored secret | Yes | No |
| Who can deploy | Anyone or anything holding the token, from any machine or CI system | Only workflows in the linked GitHub repo |
| If it leaks | Someone else can deploy to your site until you reset the token | Nothing long-lived to leak; tokens expire in minutes |
| Rotation | Manual reset in the portal, then update the secret | Not needed |

**Recommendation: GitHub identity.** It fits ADR-0006's goal of no long-lived secrets, and the portal generates the workflow for it, including the extra step that fetches the GitHub token.

**When the deployment token makes sense:**

- Deploying from somewhere other than GitHub Actions, such as Azure DevOps.
- Deploying by hand with `swa deploy` from your own machine. You may still be able to get the token from the portal for this even with GitHub identity selected, but this hasn't been confirmed; check before relying on it.

With a public repo, GitHub identity matters more: the token itself would stay hidden, but GitHub identity removes the risk of ever exposing it.

---

## Summary: SWA creation settings for this project

| Setting | Value |
|---|---|
| Source | GitHub (this repo, `main` branch) |
| Build preset | Angular |
| App location | `src/Web` |
| API location | *(empty)* |
| Output location | `dist/deadlock-dashboard/browser` |
| Deployment authorization | GitHub identity |
