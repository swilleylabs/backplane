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
Keycloak for local development) or a single-user password · xUnit v3, NSubstitute, Testcontainers. Deployed as containers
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

## Signing in

`Backplane__Authentication__Mode` picks how you sign in: `Oidc` (the default) or `Password`. There is no mode without
sign-in. Only the sign-in page, its stylesheet and `/alive` (and `/health` in Development) are anonymous.

### Password (one user, no provider)

For a dashboard only you use. There is no database, registration or password reset.

| Setting | Purpose |
|---|---|
| `Backplane__Authentication__Mode` | `Password` |
| `Backplane__Authentication__Password__Username` | Your username. It is also your user id, so modules see a new user if you change it. |
| `Backplane__Authentication__Password__PasswordHash` | A hash of your password. Environment variable or user-secrets only, never a committed file. |

Create the hash with the image, or with `dotnet run --project src/Backplane.Host -- hash-password`. It asks for the
password twice and prints the hash:

```bash
docker run --rm -it swilleylabs/backplane:latest hash-password
```

Each client address gets 10 attempts a minute. To change the password, replace the hash and restart. Browsers that are
already signed in stay signed in; to sign them out too, delete the Data Protection keys (see below) before restarting.

### Any OIDC provider

The Host signs in against any OpenID Connect provider with the authorization code flow and PKCE. Outside Development
it refuses to start when a setting is missing or the authority isn't an `https` URL.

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
docker run --rm -p 127.0.0.1:8080:8080 \
  --env-file .env \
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
`https` scheme. It would also see every visitor as the proxy, so with password sign-in they would share one attempt
limit, and anyone who can reach the sign-in page could use it up and lock you out.

`/alive` is anonymous and needs no dependencies, so it works as a health check.

`.env` holds the sign-in settings above and is never committed. Keep `127.0.0.1` in the port mapping: without it Docker
publishes the port on every interface, which can bypass a host firewall such as `ufw`.

### Behind Tailscale

[Tailscale Serve](https://tailscale.com/kb/1312/serve) makes a good proxy for a private dashboard: it terminates TLS
and only devices on your tailnet can connect. With the container running as above:

```bash
tailscale serve --bg 8080
```

Then open the `https://<machine>.<tailnet>.ts.net` address it prints. Use that address, not `http://<machine>:8080`: the
session cookie is only sent over HTTPS. Set `Backplane__ForwardedHeaders__KnownNetworks__0` to your Docker network (such as
`172.16.0.0/12`), so that the attempt limit counts each device separately. Don't use Tailscale Funnel, which makes the
dashboard public.

## Contributing

Read [AGENTS.md](AGENTS.md) and the [coding standards](docs/standards/README.md) first.
Every change goes through a pull request, with CI and a review. Most work is done by agents from
labelled issues; [docs/factory.md](docs/factory.md) explains the flow.

## License

[MIT](LICENSE)
