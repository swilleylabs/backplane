# Backplane

A self-hosted dashboard you extend with modules. The host is a Blazor Server app, set up with
YAML, that shows widgets on configurable pages. Each module is its own assembly and can add
widgets, full pages and its own data.

Backplane ships the host and a few small **example modules** that double as useful built-ins
(bookmarks, RSS feeds, ...). Anything specific to you, such as a finance app or a widget that runs
your own SQL, is a module you write. The plan is to publish Backplane as NuGet packages, so your
modules live in your own repository and reference Backplane, instead of in a fork.

> **Status:** early. The solution skeleton and CI are in place. Features are built issue by issue.

## Stack

.NET 11 / C# 15 · Blazor (Interactive Server) · Aspire · OIDC sign-in (any provider;
Keycloak for local development) · xUnit v3, NSubstitute, Testcontainers. Deployed as containers
with Docker Compose.

Modules bring their own data. The modules in this repository that store data use MySQL 8 with
[ElementSql](https://github.com/rswilley/ElementSql) and DbUp, but a module you write can use
any store, or none.

## Running locally

Prerequisites: the .NET 11 SDK, the [Aspire CLI](https://get.aspire.dev) and Docker.

```bash
dotnet run --project src/Backplane.AppHost
```

Everything requires sign-in. The AppHost starts Keycloak with the realm in
`src/Backplane.AppHost/realms/backplane-realm.json` and passes its settings to the Host. Sign in as user `dev`
with the **dev-only** password `dev-only-password`. Keycloak starts fresh each run, so edits to the realm file apply
on the next run. The realm allows the Host's launch-profile URLs (`http://localhost:5076`, `https://localhost:7220`).
The sign-in cookies are `Secure`; Chromium and Firefox accept them on `http://localhost`, Safari doesn't, so use
the `https://localhost:7220` profile there.

## Signing in (any OIDC provider)

The Host signs in against any OpenID Connect provider with the authorization code flow and PKCE. Only
`/alive` (and `/health` in Development) are anonymous. Outside Development the Host refuses to start when a setting
is missing or the authority isn't an `https` URL.

| Setting | Purpose |
|---|---|
| `Backplane__Authentication__Oidc__Authority` | The provider's issuer URL. |
| `Backplane__Authentication__Oidc__ClientId` | The client registered for Backplane. Its redirect URI is `/signin-oidc` and its post-logout URI is `/signout-callback-oidc` on your host. |
| `Backplane__Authentication__Oidc__ClientSecret` | The client secret. Environment variable or user-secrets only, never a committed file. |
| `Backplane__Authentication__Oidc__Scopes` | Optional. Default `openid profile email`. |

## Running as a container

The image is built by the .NET SDK (no Dockerfile), runs as a non-root user and listens on HTTP port 8080.
Put it behind a reverse proxy that terminates TLS.

```bash
dotnet publish src/Backplane.Host -t:PublishContainer     # builds swilleylabs/backplane:0.1.0 and :latest locally
docker run --rm -p 8080:8080 \
  -v "$PWD/backplane.yml:/config/backplane.yml:ro" \
  -v backplane-keys:/home/app \
  swilleylabs/backplane:latest
```

| Setting | Container default | Purpose |
|---|---|---|
| `Backplane__DashboardFile` | `/config/backplane.yml` | The dashboard file. A missing file is logged with its full path. |
| `Backplane__DataProtection__KeyDirectory` | `/home/app/keys` | Where cookie keys are kept. Mount a volume at `/home/app` (it exists in the image and belongs to the `app` user, so a new volume is writable) so keys survive redeploys. |
| `Backplane__ForwardedHeaders__KnownProxies__0` | none | Proxy IP whose `X-Forwarded-For`/`-Proto` headers are trusted. |
| `Backplane__ForwardedHeaders__KnownNetworks__0` | none | Same, as a CIDR network such as `172.16.0.0/12`. |

Only loopback is trusted by default. If the proxy reaches the container over a Docker network, add that
network (or the proxy's address) to `KnownNetworks`/`KnownProxies`, or the app will not see the proxy's
`https` scheme. `/alive` is anonymous and needs no dependencies, so it works as a health check.

To run it on a server with Docker Compose and Caddy (automatic TLS), see [docs/deploy.md](docs/deploy.md).

## Contributing

Read [AGENTS.md](AGENTS.md) and the [coding standards](docs/standards/README.md) first.
Every change goes through a pull request, with CI and a review. Most work is done by agents from
labelled issues; [docs/factory.md](docs/factory.md) explains the flow.

## License

[MIT](LICENSE)
