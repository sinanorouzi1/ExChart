# Roadmap and status

Last updated for the foundation delivery. Status is factual: implemented means code exists, builds
and is covered by passing tests. Nothing in progress is described as complete.

## Milestone ledger

| Milestone | State | Notes |
| --- | --- | --- |
| 1. Architecture and foundation | **partial** | solution structure, strict build settings, domain model, architecture documents, ADRs, target DB design, design-system specification. Missing: PostgreSQL, Docker, CI pipeline file, design tokens in code. |
| 2. Identity and organisation | **partial** | users, organisations and memberships persisted with tenant filters and cross-tenant tests. Missing: authentication, invitations, principal-based tenant resolution, RBAC enforcement. |
| 3. Licensing | not started | Ed25519 design documented |
| 4. Data ingestion | **partial** | CSV/XLSX/XLS parsing, header/range detection, type inference, multi-sheet selection, error handling, transactional persistence with versioning and idempotency. Missing: object storage, async worker, checkpoints, retries, preview UI. |
| 5. Data intelligence | **partial** | profiling, quality scoring, semantic types, metric/dimension detection, persisted profiles and semantic models. Missing: relationship discovery, transformation engine. |
| 6. Analytics | **partial** | aggregation engine, derived metrics, dashboard planning, visualisation choice, grounded insights, persisted dashboard drafts. Missing: chart option generation, anomaly detection, forecasting, DuckDB execution. |
| 7. Frontend product | not started | no web app; design system is specified only |
| 8. Dashboard studio | not started | |
| 9. AI capabilities | not started | architecture decision documented (allowlisted operations) |
| 10. Reporting and collaboration | not started | |
| 11. Enterprise administration | not started | health endpoint only |
| 12. Production hardening | not started | security controls documented as blocking |

## Completed and verified in this delivery

- 47 tests pass: 35 across ingestion, inference, profiling, quality, semantics, aggregation,
  planning, insights and statistics; 12 across PostgreSQL persistence and cross-tenant isolation.
- `POST /api/v1/imports/analyze` was exercised end to end against `samples/sales-sample.csv`; it
  returned 12 rows, detected date/currency/identifier columns, derived Revenue, Cost, Profit and
  Profit Margin, built five supported sections, and produced five grounded insights.
- Quality methodology and every omission are returned to the caller rather than hidden.
- An EF Core migration creates 17 tables on PostgreSQL 16; applying it, importing a workbook, and
  the isolation suite were verified against a live server. Dataset versions, columns, metrics,
  dimensions, quality issues, dashboards and import jobs persist in one transaction, with failed
  imports recorded as failed and idempotency keys honoured.

## Deliberate limitations

- The engine is synchronous and in-memory, limited to 250,000 rows; imports run inside the request
  path rather than a worker.
- Persistence is registered but not exposed over HTTP because authentication does not exist yet.
  Tenant isolation is enforced by query filters and repositories, not yet by Row-Level Security.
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

**Authentication, authorisation and isolation hardening**, in this order:

1. Password hashing, email verification, refresh-token rotation with reuse detection, session
   revocation and account lockout; organisation creation and membership invitations on top of the
   existing tables.
2. Principal-based tenant resolution (claims -> `TenantContext`) and permission policies for
   datasets, dashboards and imports; denial tests for every endpoint.
3. Row-Level Security policies plus a per-transaction connection interceptor, with RLS-specific
   tests (direct SQL without a tenant must return zero rows).
4. HTTP import endpoints (upload, status, cancel) wrapping `WorkbookImportService`, with idempotency
   keys exposed to clients.
5. Background import worker with checkpoints, retry and temporary-file cleanup.

This order makes the existing persistence reachable by real users without exposing an
unauthenticated write surface, and adds database-level defence before any deployment.

## Principal risks

| Risk | Impact | Mitigation |
| --- | --- | --- |
| Heuristic inference misclassifies a real-world file | wrong KPIs | strict parsing, explicit rationale, quality warnings; human-readable transformations planned |
| In-memory engine cannot handle enterprise files | product blocked for large customers | row guard now; DuckDB/Parquet stage next |
| Dashboard planning rules produce weak dashboards for narrow datasets | perceived low value | preconditions and recorded omissions; expandable rule set with tests |
| Deploying before auth exists | critical | security document marks it blocking; API is localhost-only |
| Scope pressure to skip tenant tests | data leak | cross-tenant suite is a release gate in the plan |
