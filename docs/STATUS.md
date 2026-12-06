# Delivery status

Last updated: 2026-12-06. This is the living snapshot; `ROADMAP_AND_STATUS.md` holds the full
milestone ledger and `SECURITY.md` the control-by-control posture.

## Done

| Area | State |
| --- | --- |
| Analytical core (CSV/XLSX/XLS ingestion, inference, profiling, quality, semantic model, aggregation, dashboard planning, insights) | Implemented, 35 tests |
| PostgreSQL persistence with EF Core migrations (identity, organisations, datasets/versions, profiles, quality, metrics, dimensions, imports, dashboards) | Implemented, migration applied |
| Tenant-scoped repositories, EF query filters, cross-tenant tests | Implemented, 12 tests |
| Transactional import persistence with versioning and idempotency | Implemented, tested |
| Password authentication (PBKDF2-SHA256, 210k iterations), account lockout | Implemented, tested |
| JWT access tokens + rotating refresh tokens with reuse detection and session revocation | Implemented, tested |
| Registration, login, refresh, logout, current-user, organisation create/list/switch | Implemented, 20 API tests |
| Tenant resolution from the validated token plus per-request membership re-check | Implemented, tested |
| Role policies for reads and imports | Implemented, tested |
| HTTP endpoints for imports, datasets and dashboards | Implemented, exercised live |
| OpenAPI/spec, web app, worker, object storage, RLS, licensing, reporting, AI | Not started |

## Verified in the latest delivery

- `dotnet build` succeeds with warnings as errors.
- **67 tests pass**: 35 analytics, 12 persistence/isolation, 20 API/HTTP/password hashing.
- `POST /api/v1/auth/register` -> `POST /api/v1/imports` -> `GET /api/v1/datasets/{id}` and
  `GET /api/v1/dashboards/{id}` were exercised against a real PostgreSQL 16 server on localhost:
  dataset version 1, dashboard with 5 sections, 401 for anonymous data access.
- Migration `20261206061217_IdentitySessions` applied; `has-pending-model-changes` reports none.

## Remaining, in priority order

1. **Database-level isolation**: Row-Level Security policies plus a per-transaction connection
   interceptor. Application filters and membership checks are in place; RLS is the missing defence
   in depth.
2. **Account lifecycle**: email verification, password reset, invitations, member role management,
   MFA, and audit logging of authentication events.
3. **Abuse controls**: rate limiting on login/refresh/import, refresh-token cleanup job, token
   revocation on password change.
4. **Background import worker** with checkpoints, retries, object storage and cancellation.
5. **Web application** (Next.js) consuming these endpoints: auth screens, import, dataset summary,
   generated dashboard.
6. **Dashboard lifecycle**: versioning, publishing, editing, visualisation option generation.
7. Licensing, reporting/export, AI assistant, collaboration, admin, observability.

## Next steps (recommended)

1. Enable PostgreSQL RLS on every tenant table with an integration test that connects directly and
   asserts zero rows without a tenant setting.
2. Add member management endpoints (invite, change role, remove) guarded by
   `OrganizationManage`, with the last-owner invariant and denial tests.
3. Add rate limiting and a refresh-token retention task; revoke all sessions on password change.
4. Build the Next.js shell against the documented API, starting with register/login and the import
   -> dashboard flow.
5. Add the background worker once object storage exists, keeping the synchronous path as a fallback.

## Running it

```bash
export EXCHART_TEST_POSTGRES='Host=127.0.0.1;Port=5432;Database=postgres;Username=postgres'
dotnet test ExChart.sln

export ConnectionStrings__Postgres='Host=127.0.0.1;Port=5432;Database=exchart;Username=postgres'
export Auth__SigningKey='<at least 32 characters>'
dotnet run --project src/ExChart.Api --urls http://127.0.0.1:5099
```

`Auth__SigningKey` is mandatory outside Development; in Development the host generates an ephemeral
key and logs a warning, and tokens do not survive a restart.
