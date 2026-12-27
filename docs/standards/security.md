# Security standards

## Authentication and authorization

- Sign-in is OIDC against Keycloak (or any OIDC provider), or a password for a single user whose
  hash comes from configuration. Both are an `ISignInMethod` in the host and end in the same cookie
  and claims (`sub`, `name`). There is no way to turn sign-in off.
- The host sets a **fallback policy that requires an authenticated user**, so every page and
  endpoint is denied unless it opts out with `[AllowAnonymous]`. Health checks, the sign-in
  endpoint and its stylesheet (`app.css`) are the only anonymous endpoints.
- Each module defines its own policies (`tasks.user`, `tasks.admin`), mapped from
  provider roles in configuration, and applies them to every page and endpoint.
- Any data that belongs to a user is filtered by the user's id in **every** query. Get the id
  from the authenticated principal, never from a route, a query string or form input.
- Endpoints that change data use antiforgery protection. Blazor forms handle this automatically,
  and minimal API endpoints must opt in.

## Secrets

- No secrets in the repository: passwords, password hashes, tokens, keys, connection strings with credentials,
  or the Keycloak client secret.
  - **Locally:** `dotnet user-secrets` and Aspire parameters.
  - **Production:** environment variables from the server's `.env`, which is never committed.
- Config files in the repo hold names and non-secret settings only. A connection is referenced
  by name (`connection: ops-db`). The string lives in a secret.
- GitHub secret scanning and push protection are enabled. If a secret is committed, **rotate it**.
  Removing it from history isn't enough.

## SQL

- All app SQL is parameterized (see [data-access.md](data-access.md)).

### User-configured queries

A module may exist to run SQL that its user configures, such as a widget that shows a query's
result. These rules keep it contained:

- Every such connection must use a **read-only database user**. Say so in the module's
  configuration docs, and warn at startup if the connection can write.
- Queries come only from config files or `.sql` files on disk, never from a web form or URL.
- Every query has a command timeout and a row limit enforced by the module.
- Results are cached according to the widget's cache setting, so a page load can't trigger
  a query storm.

## Input and output

- Validate on the server in the use-case class, even when the UI already validates.
- File imports (such as CSV): enforce a size limit, parse defensively, and never trust
  the file name or extension.
- Blazor encodes output by default. Don't use `MarkupString` on anything derived from user or
  external data.
- Outbound HTTP (RSS feeds, APIs, URLs a widget fetches) uses a typed `HttpClient` with a
  timeout. A widget that fetches a URL from config must not be able to reach internal addresses
  unless configured to.

## Logging and errors

- Never log secrets, tokens, connection strings or users' personal data.
- Users see a generic error message. Details go to the log with a correlation id.

## Dependencies

- New packages need justification (see [architecture.md](architecture.md)).
- Dependabot pull requests go through the same CI and human review as any other change.

## Repository and CI (public repo)

- **Only a label that a maintainer applies starts an agent.** Workflows never trigger agents on
  issues being opened, comments, or mentions from anyone.
- The agent workflows allow exactly one bot, `claude[bot]`, so the reviewer and fixer can run on
  pull requests the implementer opened. Never widen `allowed_bots`, and never use `'*'`.
- The two fixer jobs set `restrict_untrusted_prs: "false"`, because the action can't confirm that the
  Claude app (the agent PRs' author) has write access, and would otherwise block `dotnet`. This is safe
  only because those jobs run on `agent/*` branches of this repository alone, and only accounts with
  write access can push there: today the owner and the Claude app. Before giving anyone else write
  access, add a ruleset so that only the Claude app can push to `agent/*`. The reviewer keeps the
  restriction, since it doesn't run code.
- Never use `pull_request_target` together with a checkout of the pull request's code.
- Pull requests from forks get no secrets. Outside contributors need approval before their
  workflows run.
- No self-hosted runners.
- Deploy secrets exist only in the `production` environment, which only `main` can deploy to.
  Agent workflows never reference that environment.
- Hostnames, IPs and realm URLs stay out of committed files. They come from secrets or the
  server's `.env`.
- Agents don't change `.github/`, `CODEOWNERS`, branch rules or these standards unless the
  issue asks for it explicitly. Changes to `.github/` always need a human review.
