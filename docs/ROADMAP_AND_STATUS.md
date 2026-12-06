# Roadmap and status

Last updated for the authentication/tenancy delivery (2026-12-06). Status is factual: implemented
means code exists, builds and is covered by passing tests. Nothing in progress is described as
complete. `docs/STATUS.md` is the short living summary.

## Milestone ledger

| Milestone | State | Notes |
| --- | --- | --- |
| 1. Architecture and foundation | **partial** | solution structure, strict build settings, domain model, architecture documents, ADRs, target DB design, design-system specification. Missing: PostgreSQL, Docker, CI pipeline file, design tokens in code. |
| 2. Identity and organisation | **partial** | password auth, JWT access tokens, rotating refresh sessions with reuse detection, lockout, organisation create/list/switch, principal-based tenant resolution and role policies are implemented and tested. Missing: email verification, password reset, invitations, member role management, MFA, audit log. |
| 3. Licensing | not started | Ed25519 design documented |
| 4. Data ingestion | **partial** | CSV/XLSX/XLS parsing, header/range detection, type inference, multi-sheet selection, error handling, transactional persistence with versioning and idempotency, authenticated HTTP upload. Missing: object storage, async worker, checkpoints, retries, cancellation, preview UI. |
| 5. Data intelligence | **partial** | profiling, quality scoring, semantic types, metric/dimension detection, persisted profiles and semantic models. Missing: relationship discovery, transformation engine. |
| 6. Analytics | **partial** | aggregation engine, derived metrics, dashboard planning, visualisation choice, grounded insights, persisted dashboard drafts. Missing: chart option generation, anomaly detection, forecasting, DuckDB execution. |
| 7. Frontend product | not started | no web app; design system is specified only |
| 8. Dashboard studio | not started | |
| 9. AI capabilities | not started | architecture decision documented (allowlisted operations) |
| 10. Reporting and collaboration | not started | |
| 11. Enterprise administration | not started | health endpoint only |
| 12. Production hardening | not started | security controls documented as blocking |

## Completed and verified in this delivery

- 67 tests pass: 35 across ingestion, inference, profiling, quality, semantics, aggregation,
  planning, insights and statistics; 12 across PostgreSQL persistence and cross-tenant isolation;
  20 across HTTP authentication, tenancy, imports and password hashing.
- `POST /api/v1/imports/analyze` was exercised end to end against `samples/sales-sample.csv`; it
  returned 12 rows, detected date/currency/identifier columns, derived Revenue, Cost, Profit and
  Profit Margin, built five supported sections, and produced five grounded insights.
- Quality methodology and every omission are returned to the caller rather than hidden.
- Two EF Core migrations create 18 tables on PostgreSQL 16; applying them, importing a workbook,
  and the isolation suite were verified against a live server. Dataset versions, columns, metrics,
  dimensions, quality issues, dashboards and import jobs persist in one transaction, with failed
  imports recorded as failed and idempotency keys honoured.
- Registration issues a session; authenticated `POST /api/v1/imports` persisted a dataset and a
  5-section dashboard, `GET /datasets/{id}` and `GET /dashboards/{id}` returned them, and anonymous
  access returned 401 in a live run.
- Refresh tokens are stored hashed and rotate; replaying a rotated token revokes the session.
  Tenant membership is re-checked from the database on every authenticated request.

## Deliberate limitations

- The engine is synchronous and in-memory, limited to 250,000 rows; imports run inside the request
  path rather than a worker.
- Authentication lacks email verification, password reset, invitations, member administration,
  MFA and audit logging. Rate limiting is limited to per-account lockout.
- Tenant isolation is enforced by query filters, repositories and per-request membership checks, not
  yet by Row-Level Security. The stateless `/imports/analyze` endpoint remains anonymous.
- Anomaly detection, forecasting, geographic maps, reporting and AI are not implemented; the
  dashboard plan states the anomaly omission explicitly rather than faking a section.
- `.xls` support is implemented via ExcelDataReader but has no test fixture.

## Required documents

Present: README, ARCHITECTURE, ARCHITECTURE_DECISIONS, DATABASE_DESIGN, ER_DIAGRAM,
API_DOCUMENTATION, SECURITY, LICENSING, DEPLOYMENT, DEVELOPMENT_GUIDE, TESTING, DATA_PROCESSING,
ANALYTICS_ENGINE, DESIGN_SYSTEM, ROADMAP_AND_STATUS.

Still required, and intentionally not stubbed: PRODUCT_REQUIREMENTS (derived from the brief),
AI_ARCHITECTURE (beyond the ADR), OPERATIONS_RUNBOOK, BACKUP_AND_RECOVERY, RELEASE_PROCESS. They
depend on persisted infrastructure that does not exist yet, and writing them now would describe
hypothetical behavior.

## Recommended next milestone

**Isolation hardening, account lifecycle and the first web surface**, in this order:

1. Row-Level Security policies plus a per-transaction connection interceptor, with tests that
   connect directly and assert zero rows without a tenant setting.
2. Member administration: invitations, role changes and removal guarded by `OrganizationManage`,
   with a last-owner invariant and denial tests.
3. Account lifecycle: email verification, password reset, MFA, session revocation on password
   change, rate limiting on login/refresh/import and refresh-token cleanup.
4. Background import worker with object storage, checkpoints, retry and cancellation.
5. Next.js web app: register/login, import, dataset summary and generated dashboard view.
6. Dashboard lifecycle (versioning, publishing, editing) and visualisation option generation.

This order closes the database-level isolation gap and account-recovery hole before exposing the
API to real users, then turns the existing endpoints into a usable product.

## Principal risks

| Risk | Impact | Mitigation |
| --- | --- | --- |
| Heuristic inference misclassifies a real-world file | wrong KPIs | strict parsing, explicit rationale, quality warnings; human-readable transformations planned |
| In-memory engine cannot handle enterprise files | product blocked for large customers | row guard now; DuckDB/Parquet stage next |
| Dashboard planning rules produce weak dashboards for narrow datasets | perceived low value | preconditions and recorded omissions; expandable rule set with tests |
| Deploying without RLS, verification or rate limits | critical | security document marks these blocking; API remains localhost-only |
| Session theft or leaked refresh token | account takeover | short access tokens, hashed rotating refresh tokens, reuse revokes the session |
| Scope pressure to skip tenant tests | data leak | cross-tenant suite is a release gate in the plan |
