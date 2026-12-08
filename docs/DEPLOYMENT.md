# Deployment

Status: the local API run and the PostgreSQL 16 persistence path (migration applied, integration
tests passing) are verified. The container topology is implemented in this repository: a
multi-stage API image (`src/ExChart.Api/Dockerfile`), a standalone Next.js web image
(`web/Dockerfile`) and a Compose stack (`docker-compose.yml`). The publish and production-build
steps those images run are verified locally. The images themselves have **not** been built in the
development environment, because it has no Docker daemon; see "Verified vs unverified".

## Local development (verified)

Requires the .NET 9 SDK.

```bash
dotnet build ExChart.sln
dotnet test ExChart.sln

# apply the checked-in migration to a development database
export EXCHART_POSTGRES='Host=127.0.0.1;Port=5432;Database=exchart;Username=postgres'
dotnet ef database update --project src/ExChart.Infrastructure --startup-project src/ExChart.Infrastructure

# run the API (persistence is registered only when ConnectionStrings:Postgres is set)
export ConnectionStrings__Postgres="$EXCHART_POSTGRES"
export Auth__SigningKey='replace-with-at-least-32-characters'
dotnet run --project src/ExChart.Api --urls http://127.0.0.1:5099
curl -F 'file=@samples/sales-sample.csv' http://127.0.0.1:5099/api/v1/imports/analyze
```

The analysis endpoint does not require a database. Accounts, imports and dashboard reads require
`ConnectionStrings__Postgres` and `Auth__SigningKey` (only in Development may the key be omitted,
and then an ephemeral key is logged). The API listens on the URL you pass; nothing binds publicly by
default.

## Docker Compose (self-hosted)

### Services

| Service | Image | Purpose |
| --- | --- | --- |
| `postgres` | `postgres:16-alpine` | Database with a named `pgdata` volume and a `pg_isready` health check |
| `migrate` | `exchart-api:migrate` | One-shot `dotnet ef database update`; exits 0 before the API starts |
| `api` | `exchart-api:local` | ASP.NET Core API on container port 8080, run as the non-root `app` user |
| `web` | `exchart-web:local` | Next.js standalone server on port 3000, proxying `/api/*` to `api:8080` |

The API is built release-only (`dotnet publish -c Release`) from the repository root, so the image
context includes the shared build properties and central package versions. The web image runs
`npm ci` against the committed lockfile, then `next build` with `output: "standalone"`, and ships
only the standalone server plus static assets.

### Quick start

```bash
cp .env.example .env
# edit .env: at minimum set AUTH_SIGNING_KEY (32+ characters) and POSTGRES_PASSWORD
docker compose up --build -d
docker compose ps
```

Open `http://localhost:3000` for the web app and `http://127.0.0.1:5099/swagger` for the API.
Register an account, then upload `samples/sales-sample.csv`.

Only the web port is published on all interfaces. PostgreSQL (host `55432`) and the API (host
`5099`) bind to `127.0.0.1`, because the browser only needs the web origin.

### Operations

```bash
docker compose logs -f api            # follow API logs
docker compose run --rm migrate      # re-apply migrations after pulling changes
docker compose build && docker compose up -d   # rebuild both application images
docker compose down                   # stop, keep the database volume
docker compose down -v                # stop and delete the database volume
```

The stack refuses to start without `AUTH_SIGNING_KEY`; Compose fails with the variable name rather
than starting an API that cannot issue tokens. With an empty `EMAIL_HOST` the API keeps the logging
email sender, so verification and reset links appear only in `docker compose logs api`.

### Notes and limits

- `next.config.ts` resolves the `/api` rewrite at build time, so the web image must be rebuilt if
  the API origin changes. The Compose build arg `EXCHART_API_URL` (default `http://api:8080`) is
  what the image is compiled with.
- Nothing here terminates TLS, sets HSTS or applies per-IP limits at the edge. Put a reverse proxy
  in front of the `web` service before exposing it beyond localhost.
- Secrets arrive as environment variables from `.env` (git-ignored). Use the platform secret store
  instead of a file on the host for anything real.
- There is no `worker` container: imports run in-request and there is no object storage yet, so no
  extra service exists to containerise.
- No resource limits, restart policies beyond the migration job's `restart: "no"`, or log rotation
  are configured.

## Target topology (design)

```
internet -> reverse proxy (TLS, HSTS, rate limits)
              |-- web (Next.js, static + server routes)
              |-- api (ASP.NET Core)
              |-- worker (imports, reports, scheduled jobs)

api/worker -> PostgreSQL (metadata, RLS, jobs)
           -> MinIO / S3 (uploaded files, exports)
           -> DuckDB + Parquet (analytical execution, local volume)
           -> Redis (optional cache; not required for correctness)
```

The `web`, `api` and `postgres` parts of this diagram are implemented in Compose. The worker, object
storage, DuckDB store and cache are not implemented, so they are absent from the stack rather than
present but fake. One API and one worker from the same image, different entrypoint, remains the
plan; Compose is the supported self-hosted install.

## Configuration

| Variable | Purpose |
| --- | --- |
| `ConnectionStrings__Postgres` | PostgreSQL connection (required for persistence) |
| `Auth__SigningKey` | HMAC signing key, at least 32 characters (required outside Development) |
| `App__PublicUrl` | Absolute public URL used in verification and reset links |
| `Email__Host`, `Email__Port`, `Email__EnableSsl`, `Email__UserName`, `Email__Password`, `Email__FromAddress` | SMTP delivery; an empty `Email__Host` keeps the logging sender |
| `Auth__Issuer`, `Auth__Audience` | token issuer and audience (defaults `exchart`, `exchart-api`) |
| `Auth__AccessTokenMinutes`, `Auth__RefreshTokenDays` | token lifetimes (defaults 15 and 30) |
| `Auth__MaxFailedLoginAttempts`, `Auth__LockoutMinutes` | lockout policy (defaults 5 and 15) |
| `Storage__Endpoint`, `Storage__Bucket`, `Storage__AccessKey`, `Storage__SecretKey` | S3-compatible storage (not implemented) |
| `Auth__Authority`, `Auth__Audience` | OIDC provider (not implemented) |
| `License__PublicKey` | embedded vendor verification key (not implemented) |
| `Analytics__MaxRowsInMemory` | engine row guard (not implemented) |
| `Ai__Provider`, `Ai__BaseUrl` | assistant provider (not implemented) |
| `Telemetry__Enabled` | opt-in OpenTelemetry export (not implemented) |

Compose maps `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD`, `AUTH_SIGNING_KEY`,
`APP_PUBLIC_URL` and the `EMAIL_*` variables onto the application configuration keys above. See
`.env.example` for the full list with local defaults.

Secrets come from the platform secret store, never from source control or images. The vendor private
licence key never appears in any deployment.

## Upgrade and rollback (target)

1. Back up PostgreSQL and the object store (see backup document, pending).
2. Apply migrations forward only; expand/backfill/contract across releases.
3. Deploy API, then worker, then web, with health checks gating rollout.
4. Roll back application images first; database migrations are designed to be backward compatible
   for one release so a rollback does not require a restore.

## Verified vs unverified

| Item | State |
| --- | --- |
| Local build, tests, API run and upload | verified |
| PostgreSQL 16 migrations, import persistence, cross-tenant isolation | verified against a local server |
| Register, token issuance, authenticated import, dataset/dashboard reads over HTTP | exercised live |
| API release publish and running the published binary (`/api/v1/health` returns 200) | verified |
| Next.js standalone build, starting its `server.js` (web routes return 200) | verified |
| Compose file parses and interpolates; migration/API share one connection anchor | verified as YAML and interpolation |
| `docker build` of either image | not built here: the development environment has no Docker daemon |
| Compose stack end-to-end (`docker compose up`) | not exercised here |
| Public hosting of the API | not attempted (and unsafe: no MFA, no audit log, no configured email provider) |
| Backup/restore rehearsal | not performed |
