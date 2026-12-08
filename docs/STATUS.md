# Delivery status

Last updated: 2026-12-08. This is the living snapshot; `ROADMAP_AND_STATUS.md` holds the milestone
ledger and `SECURITY.md` the control-by-control posture.

## Done

| Area | State |
| --- | --- |
| Analytical core (CSV/XLSX/XLS ingestion, inference, profiling, quality, semantic model, aggregation, dashboard planning, insights) | Implemented, 35 tests |
| PostgreSQL persistence, 4 EF Core migrations, 22 application tables | Implemented, applied |
| Tenant-scoped repositories and EF query filters | Implemented, tested |
| Row-Level Security policies on 17 tenant tables plus a per-command session interceptor | Implemented, proven with a non-superuser role |
| Transactional import with dataset versioning and idempotency | Implemented, tested |
| Computed widget values (KPI, category and monthly series) persisted with each version | Implemented, tested |
| Password authentication (PBKDF2-SHA256, 210k iterations), account lockout | Implemented, tested |
| JWT access tokens and rotating refresh tokens with reuse detection | Implemented, tested |
| Registration, login, refresh, logout, current user, organisation create/list/switch | Implemented, tested |
| Tenant resolution from the validated token plus per-request membership re-check | Implemented, tested |
| Role policies for reads, imports, organisation administration and dashboard management | Implemented, tested |
| HTTP endpoints for imports, datasets, dashboards, revisions and widgets | Implemented, exercised live |
| Member administration (list/add/change role/remove) with last-owner invariant | Implemented, tested |
| Invitations (create/accept/revoke), hashed and single-use | Implemented, tested |
| Password change and password reset revoke every session | Implemented, tested |
| Email verification (single-use hashed token, 24h) | Implemented, tested |
| Password reset by email (single-use hashed token, 1h, no account disclosure) | Implemented, tested |
| Pluggable `IEmailSender`; default implementation logs messages in full | Implemented (no provider configured) |
| Rate limiting on auth and imports; refresh-token cleanup service | Implemented |
| Dashboard editing, publishing, unpublishing, immutable version snapshots and restore | Implemented, tested |
| OpenAPI/Swagger UI | Implemented |
| Next.js 15 web application (auth, verification, password reset, dashboards with charts, imports, datasets, team) | Implemented, production build passes |
| Docker: multi-stage API image, one-shot migration target, Next.js standalone web image, Compose stack with PostgreSQL and health checks | Implemented; publish/standalone build verified, images not built here (no Docker daemon) |
| MFA, audit log, background worker, object storage, reporting, AI, licensing | Not started |

## Verified in the latest delivery

- `dotnet build` succeeds with warnings as errors.
- **80 tests pass**: 35 analytics, 13 persistence/isolation/RLS, 32 API/HTTP.
- Migration `20261206215117_AccountLifecycleAndDashboardStudio` applied; `has-pending-model-changes`
  reports none.
- RLS test connects as a non-owner, non-superuser role and asserts zero rows without a tenant
  setting, one organisation's rows with it, and a rejected cross-tenant insert.
- Live run through the web proxy: register → import `samples/sales-sample.csv` → dashboard with 5
  sections, 10 widgets and 28 computed values → edit (v2) → publish (v3) → revision history.
- `npm run typecheck` and `npm run build` pass for `web/`.

## Not verified

- The web UI was not clicked through in a browser. Its pages compile, its API proxy answered 200 and
  the API flow above ran through that proxy, but layout and interaction were not visually checked.
- Email is logged, not delivered: no transactional provider is configured, so verification and
  reset links only appear in the API log.

## Remaining, in priority order

1. **Email delivery**: implement `IEmailSender` against a transactional provider, and decide whether
   sign-in should require a verified address. Today verification is advisory.
2. **Identity hardening**: MFA (TOTP + recovery codes), audit logging of authentication and
   permission events, CAPTCHA on registration and reset.
3. **RLS completeness**: `organization_members`, `users`, `organizations` and `refresh_tokens` are
   intentionally outside the policy set because sign-in must read memberships before a tenant
   exists. A user-scoped policy (`app.user_id`) would close this; deployments must also connect as a
   non-owner, non-superuser role or RLS is bypassed.
4. **Background import worker** with object storage, checkpoints, retries, cancellation and job
   progress. The synchronous path stays as the fallback.
5. **Interactive dashboards**: execute widget filters and date ranges against stored rows; today the
   values are computed once per immutable version and filters are declarative.
6. **Reporting/export, AI assistant, licensing, collaboration, admin console, observability.**

## Next steps (recommended)

1. Configure the email provider and make verified email a login precondition behind a setting.
2. Add the worker + object storage so large imports leave the request path.
3. Store row-level facts (DuckDB/Parquet or JSONB) and execute filters server-side.
4. Add audit logging before onboarding external users.
5. Add MFA and recovery codes.

## Running it

```bash
export EXCHART_TEST_POSTGRES='Host=127.0.0.1;Port=5432;Database=postgres;Username=postgres'
dotnet test ExChart.sln

export ConnectionStrings__Postgres='Host=127.0.0.1;Port=5432;Database=exchart;Username=postgres'
export Auth__SigningKey='<at least 32 characters>'
export App__PublicUrl='http://localhost:3000'
dotnet run --project src/ExChart.Api --urls http://127.0.0.1:5099

cd web && npm install && npm run dev   # http://localhost:3000, proxies /api to :5099
```

`Auth__SigningKey` is mandatory outside Development; in Development the host generates an ephemeral
key and logs a warning, and tokens do not survive a restart. The web app proxies `/api/*` to
`EXCHART_API_URL` (default `http://127.0.0.1:5099`), so no CORS configuration is needed.
