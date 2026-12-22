# Deploying with Docker Compose

This runs Backplane on a VPS or homelab: the Host image from GHCR and [Caddy](https://caddyserver.com)
as the reverse proxy, which gets and renews the TLS certificate. Only Caddy publishes ports (80 and 443).
The Host is reachable only on the Compose network. The files are in [`deploy/`](../deploy).

## Prerequisites

- Docker with the Compose plugin (`docker compose version`).
- A domain name that points at the server, with ports 80 and 443 open.
- An OIDC client at your provider (any provider; see [below](#configuring-the-oidc-client)).

## First deploy

1. Copy the `deploy/` folder to the server.
2. Create the settings file and fill it in. `.env` is git-ignored and holds the only secret:
   ```bash
   cp .env.example .env
   ```
   `BACKPLANE_DOMAIN`, `BACKPLANE_TAG`, `BACKPLANE_OIDC_AUTHORITY`, `BACKPLANE_OIDC_CLIENT_ID` and
   `BACKPLANE_OIDC_CLIENT_SECRET` are explained in the file.
3. Create your dashboard file next to `compose.yml` as `backplane.yml`. Start from
   [`backplane.example.yml`](../backplane.example.yml).
4. Check the setup, then start it:
   ```bash
   docker compose config --quiet
   docker compose up -d
   docker compose ps
   ```
5. Open `https://<domain>`. You are sent to the provider to sign in.

Don't put real hostnames, IPs or secrets in committed files. They belong in `.env`.

## Configuring the OIDC client

At your provider, create a confidential client with the authorization code flow and set:

| Setting | Value |
|---|---|
| Redirect URI | `https://<domain>/signin-oidc` |
| Post-logout redirect URI | `https://<domain>/signout-callback-oidc` |

Put the provider's authority (issuer) URL, the client id and the client secret in `.env`.

## Editing the dashboard

Edit `backplane.yml` on the server. The file is mounted read-only, and the Host reads it at startup,
so restart to apply a change:

```bash
docker compose restart backplane
```

## Updating and rolling back

```bash
docker compose pull && docker compose up -d
```

Every merge to `main` publishes `latest`, the version (for example `0.1.0`) and `sha-<short sha>`.
To roll back, set `BACKPLANE_TAG` in `.env` to the previous tag and run `docker compose up -d`.
Pin a version instead of `latest` if you want updates only when you choose.

## Where things live

| What | Where |
|---|---|
| Data Protection keys (sign-in cookies) | the `backplane_keys` volume, `/data/keys` in the container |
| Certificates and Caddy's account | the `backplane_caddy-data` and `backplane_caddy-config` volumes |
| Dashboard file | `deploy/backplane.yml` on the host |

Volumes survive `docker compose down` and image updates. Don't use `down -v` unless you want to lose them:
without the keys everyone is signed out, and without Caddy's data a new certificate is requested
(Let's Encrypt limits how often).

## Homelab: no public domain

Caddy's automatic certificates need a public domain. Without one:

- **Internal TLS.** Set `BACKPLANE_DOMAIN` to a name on your network and add `tls internal` inside the
  site block in `Caddyfile`. Caddy then signs with its own CA; trust that CA on your devices
  (the root certificate is in the `caddy-data` volume).
  `localhost` already uses it, which is handy for a trial run.
- **A tunnel** (Cloudflare Tunnel, Tailscale and similar) that terminates TLS and forwards to
  Caddy. The OIDC redirect URI must use the address that users open.

The RSS module refuses to fetch feeds on private addresses. If a feed is served from your own network,
add `Modules__Rss__AllowPrivateAddresses: "true"` to the `backplane` service's `environment`. Only do
this when you trust everyone who can edit the dashboard file.
