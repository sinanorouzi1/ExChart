# Roadmap and status

Last updated for the account-lifecycle, RLS, dashboard-studio and web-app delivery (2026-12-06).
Status is factual: implemented means code exists, builds and is covered by passing tests. Nothing in
progress is described as complete. `docs/STATUS.md` is the short living summary.

## Milestone ledger

| Milestone | State | Notes |
| --- | --- | --- |
| 1. Architecture and foundation | **partial** | solution structure, strict build settings, domain model, architecture documents, ADRs, target DB design, design-system specification. PostgreSQL and Docker images/Compose are in place. Missing: CI pipeline file, design tokens in code. |
| 2. Identity and organisation | **partial** | password auth, JWT access tokens, rotating refresh sessions with reuse detection, lockout, organisation create/list/switch, principal-based tenant resolution, role policies, email verification, password reset, invitations, member role management, rate limiting and refresh-token cleanup are implemented and tested. Missing: MFA, audit log, a configured email provider. |
| 3. Licensing | not started | Ed25519 design documented |
| 4. Data ingestion | **partial** | CSV/XLSX/XLS parsing, header/range detection, type inference, multi-sheet selection, error handling, transactional persistence with versioning and idempotency, authenticated HTTP upload. Missing: object storage, async worker, checkpoints, retries, cancellation, preview UI. |
| 5. Data intelligence | **partial** | profiling, quality scoring, semantic types, metric/dimension detection, persisted profiles and semantic models. Missing: relationship discovery, transformation engine. |
| 6. Analytics | **partial** | aggregation engine, derived metrics, dashboard planning, visualisation choice, grounded insights, persisted dashboard drafts and computed widget values (KPI, category and monthly series). Missing: interactive filter execution, anomaly detection, forecasting, DuckDB execution. |
| 7. Frontend product | **partial** | Next.js 15 app with register/login, email verification, password reset, dashboard list and viewer (SVG KPI/bar/line/donut/table), imports, dataset detail and team administration. Missing: visual review in a browser, i18n, accessibility audit. |
| 8. Dashboard studio | **partial** | presentation editing, publish/unpublish, immutable JSONB snapshots, revision listing, snapshot retrieval and restore. Missing: widget reordering/adding, layout control, chart-type switching. |
| 9. AI capabilities | not started | architecture decision documented (allowlisted operations) |
| 10. Reporting and collaboration | not started | |
| 11. Enterprise administration | not started | health endpoint only |
| 12. Production hardening | not started | security controls documented as blocking |

## Completed and verified in this delivery

- **80 tests pass**: 35 across ingestion, inference, profiling, quality, semantics, aggregation,
  planning, insights and statistics; 13 across persistence, cross-tenant isolation and RLS; 32
  across HTTP authentication, account lifecycle, tenancy, imports, dashboard studio and hashing.
- Four EF Core migrations create 22 application tables on PostgreSQL 16. Dataset versions, columns,
  metrics, dimensions, quality issues, dashboards, computed widget values and import jobs persist in
  one transaction, with failed imports recorded as failed and idempotency keys honoured.
- Row-Level Security is enabled and forced on 17 tenant tables. The test switches to a non-owner,
  non-superuser role and asserts zero rows without a tenant setting, only the active organisation's
  rows with it, and a rejected cross-tenant insert.
- Email verification and password reset issue hashed single-use tokens; reset revokes every session.
  A test captures the logged message and follows the link.
- Dashboard editing, publishing and restoring record snapshots; a test asserts version numbers,
  published flags, snapshot content and restore semantics, and that viewers receive 403.
- Widget values are computed at import from the real rows: a test asserts that the KPI total equals
  the sum of its category breakdown for the same metric.
- A live run through the web proxy registered a user, imported `samples/sales-sample.csv`, loaded a
  5-section/10-widget dashboard carrying 28 computed values, edited it to v2, published it to v3,
  and listed both revisions.
- The Next.js application passes `npm run typecheck` and `npm run build` (9 routes).

## Deliberate limitations

- The engine is synchronous and in-memory, limited to 250,000 rows; imports run inside the request
  path rather than a worker.
- Authentication lacks MFA and audit logging. Email verification is advisory and the default email
  sender only writes the message to the log.
- Tenant isolation is enforced by query filters, repositories, per-request membership checks and RLS
  on tenant data. `users`, `organizations`, `organization_members` and `refresh_tokens` remain
  application-guarded because sign-in must read memberships before a tenant exists; RLS is bypassed
  when the application connects as a superuser or table owner. The stateless `/imports/analyze`
  endpoint remains anonymous.
- Dashboard widget values are computed once per immutable version; filters are declarative and not
  executed, and row-level facts are not stored.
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

**Delivering email, background processing and interactive analytics**, in this order:

1. Implement `IEmailSender` against a transactional provider and make verified email a login
   precondition behind a configuration setting.
2. MFA (TOTP + recovery codes) and an append-only audit log for authentication and permission
   events.
3. Background import worker with object storage, checkpoints, retry, cancellation and progress.
4. Persist row-level facts and execute widget filters/date ranges server-side, then let the studio
   reorder and add widgets.
5. Extend RLS with a user-scoped policy for membership tables and ship a dedicated database role.
6. Reporting/export, AI assistant, licensing and collaboration.

Email and the worker are the two gaps that block real users: without a provider nobody can verify
an address or recover an account, and without a worker large imports stay inside the request.

## Principal risks

| Risk | Impact | Mitigation |
| --- | --- | --- |
| Heuristic inference misclassifies a real-world file | wrong KPIs | strict parsing, explicit rationale, quality warnings; human-readable transformations planned |
| In-memory engine cannot handle enterprise files | product blocked for large customers | row guard now; DuckDB/Parquet stage next |
| Dashboard planning rules produce weak dashboards for narrow datasets | perceived low value | preconditions and recorded omissions; expandable rule set with tests |
| Deploying without RLS, verification or rate limits | critical | security document marks these blocking; API remains localhost-only |
| Session theft or leaked refresh token | account takeover | short access tokens, hashed rotating refresh tokens, reuse revokes the session |
| Scope pressure to skip tenant tests | data leak | cross-tenant suite is a release gate in the plan |
