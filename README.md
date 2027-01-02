# Backplane

A self-hosted dashboard you extend with modules. The host is a Blazor Server app, set up with
YAML, that shows widgets on configurable pages. Each module is its own assembly and can add
widgets, full pages and its own data.

Backplane ships the host and a few small **example modules** that double as useful built-ins
(bookmarks, RSS feeds, market cycles). Anything specific to you, such as a finance app or a widget that runs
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

## Market cycles module

Estimates once every weekday which season of the economic cycle the US economy is in (spring, summer, autumn or
winter), from nine economic series and from how sectors and asset classes perform. It can also list strong companies
whose price has fallen a lot. Every run is kept in MySQL, so `/marketcycles` shows how the estimate, each indicator,
each sector's rank and the list of companies have changed, and lets you open any earlier day. It is a port of
[market-cycles](https://github.com/rswilley/market-cycles). It is information, not investment advice.

The module is off by default. It needs a MySQL 8 database and a
[free FRED key](https://fred.stlouisfed.org/docs/api/api_key.html). Locally, set the key and the AppHost starts MySQL
and turns the module on. The history is kept in the Docker volume `backplane-mysql`.

```bash
dotnet user-secrets set Parameters:fred-api-key <key> --project src/Backplane.AppHost
```

Elsewhere, set:

| Setting | Default | Purpose |
|---|---|---|
| `Modules__MarketCycles__Enabled` | `false` | Turns the module on. |
| `Modules__MarketCycles__FredApiKey` | none | Required. Environment variable or user-secrets only. |
| `ConnectionStrings__backplane` | none | Required. The tables are created at startup. |
| `Modules__MarketCycles__Connection` | `backplane` | The name of the connection string to use. |
| `Modules__MarketCycles__RunAt` | `17:37` | When to run. A missed run is made up at the next start, for the latest day only. |
| `Modules__MarketCycles__TimeZone` | `America/New_York` | The time zone of `RunAt`. |
| `Modules__MarketCycles__MacroWeight` | `0.6` | How much the economic data counts, from 0 to 1. Market performance gets the rest. |
| `Modules__MarketCycles__ScreenStocks` | `true` | Whether to look for companies. |
| `Modules__MarketCycles__Indexes__0` | `sp500` | Indexes to screen: `sp500`, `sp400`, `sp600`. |
| `Modules__MarketCycles__Tickers__0` | none | Tickers to screen instead of an index. |
| `Modules__MarketCycles__MinDrawdown` | `0.20` | How far below its 52-week high a stock must be. |

To show the current season on a dashboard page, add the widget:

```yaml
- type: marketcycles.season
  title: Economy
  compareDays: 30 # optional; what the changes are measured against
```

Prices and company figures come from Yahoo Finance's unofficial endpoints, and index members from Wikipedia. Either can
change without notice. If only the company list fails, the run is saved without it.

## Contributing

Read [AGENTS.md](AGENTS.md) and the [coding standards](docs/standards/README.md) first.
Every change goes through a pull request, with CI and a review. Most work is done by agents from
labelled issues; [docs/factory.md](docs/factory.md) explains the flow.

## License

[MIT](LICENSE)
