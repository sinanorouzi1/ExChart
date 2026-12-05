# Deployment

Status: only the local development run is verified. The container topology below is the target and
has **not** been built or exercised; there are no Dockerfiles yet.

## Local development (verified)

Requires the .NET 9 SDK.

```bash
dotnet build ExChart.sln
dotnet test ExChart.sln
dotnet run --project src/ExChart.Api --urls http://127.0.0.1:5099
curl -F 'file=@samples/sales-sample.csv' http://127.0.0.1:5099/api/v1/imports/analyze
```

No database, cache or object storage is needed for the current analysis endpoint. The API listens
on the URL you pass; nothing binds publicly by default.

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

One API and one worker from the same image, different entrypoint. Compose is the supported
self-hosted install; the vendor-managed deployment runs the same images with per-tenant isolation.

## Configuration (planned)

| Variable | Purpose |
| --- | --- |
| `ConnectionStrings__Postgres` | PostgreSQL connection |
| `Storage__Endpoint`, `Storage__Bucket`, `Storage__AccessKey`, `Storage__SecretKey` | S3-compatible storage |
| `Auth__Authority`, `Auth__Audience` | OIDC provider |
| `License__PublicKey` | embedded vendor verification key (public only) |
| `Analytics__MaxRowsInMemory` | engine row guard |
| `Ai__Provider`, `Ai__BaseUrl` | assistant provider (credential stored encrypted, never in env for tenant keys) |
| `Telemetry__Enabled` | opt-in OpenTelemetry export; off by default self-hosted |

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
| Public hosting of the API | not attempted (and unsafe: no authentication) |
| Docker image build and Compose stack | not built |
| PostgreSQL migration | not written |
| Backup/restore rehearsal | not performed |
