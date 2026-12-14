# 0008. Use the official deadlock-api C# client as a git submodule

- Status: Accepted
- Date: 2026-12-13

## Context and Problem Statement

The collector function needs to call [deadlock-api.com](https://api.deadlock-api.com/docs). The API publishes an OpenAPI specification, and its maintainers generate clients for several languages in [deadlock-api/openapi-clients](https://github.com/deadlock-api/openapi-clients). The repo regenerates them daily and pushes to `master`.

The C# client isn't published to NuGet. The maintainers' instructions are to clone the repository and add a project reference to `csharp/src/DeadlockApiClient/DeadlockApiClient.csproj`.

The generated client targets `net10.0` and includes:

- dependency-injection setup through `ConfigureApi`
- a client-side rate limiter (`RateLimitProvider`, the default token provider)
- hooks for Polly retry, timeout and circuit-breaker policies on the `HttpClient`

The API also documents load shedding: under load it returns `503` or `504` responses with a `Retry-After` header, and it asks clients not to send many uncached requests in parallel.

How should the API project get a typed client for deadlock-api.com?

## Decision Drivers

- Don't write and maintain a rate limiter, retry policies or `HttpClient` plumbing by hand
- Builds must be reproducible, so an upstream regeneration can't change the build without notice
- The client code must be available to CI builds (GitHub Actions)
- Keep the setup simple enough to understand as a learning project

## Considered Options

1. Add the openapi-clients repository as a git submodule and reference its C# project
2. Plain `git clone` into the repository, as the upstream README suggests
3. Generate a client from a saved copy of `openapi.json` with Kiota or NSwag
4. Hand-write a small typed `HttpClient` for the few endpoints needed

## Decision Outcome

Chosen option: **Option 1, a git submodule**:

- The submodule is at `external/openapi-clients`.
- It is marked `shallow = true` and follows the `master` branch in `.gitmodules`.
- `src/Api` has a `ProjectReference` to `external/openapi-clients/csharp/src/DeadlockApiClient/DeadlockApiClient.csproj`.
- The Function App deploy workflow checks out submodules (`actions/checkout` with `submodules: true`).

The parent repository pins the submodule to one commit. Updating is a deliberate step: run `git submodule update --remote`, rebuild, and commit the new pointer.

### Consequences

- Good: Rate limiting, retries, timeouts and DI registration come from the upstream client instead of hand-written code.
- Good: The client matches the published API specification. Updating it is one command, at a time chosen by this project.
- Good: Pinning a commit keeps builds reproducible, despite upstream's daily regeneration.
- Bad: Contributors must clone with `--recurse-submodules`, or run `git submodule update --init` afterwards. Otherwise the API project won't build.
- Bad: The submodule contains clients for every language, not just C#. The shallow checkout keeps this small, but it isn't zero.
- Bad: Generated code can rename types or methods between versions, so an update may require code changes. Pinning means this happens only when this project chooses to update.
- Bad: The client's package versions (`Microsoft.Extensions.*`, Polly) are set by the upstream csproj and may differ from the API project's own versions.
- Bad: The client's defaults should be reviewed against the API's load-shedding guidance, in particular honouring `Retry-After` on `503`.

## Pros and Cons of the Other Options

- **Plain `git clone`:** what upstream documents, but Git doesn't track the cloned repo's files. The parent repo would record only a pointer without the URL, so CI builds would fail. It also has no version pinning that is visible in the parent repo. Rejected.
- **Generate from a saved `openapi.json` (Kiota/NSwag):** fully under this project's control and can be limited to the endpoints used. However, it needs a generator tool and a regeneration step, and you still configure resilience yourself. Rejected for now; it remains the fallback if the submodule becomes a burden.
- **Hand-written typed `HttpClient`:** least setup for 2–3 endpoints, but rate limiting, retries and models would all be maintained here. Rejected.
