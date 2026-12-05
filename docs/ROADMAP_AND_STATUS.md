# Roadmap and status

Last updated for the foundation delivery. Status is factual: implemented means code exists, builds
and is covered by passing tests. Nothing in progress is described as complete.

## Milestone ledger

| Milestone | State | Notes |
| --- | --- | --- |
| 1. Architecture and foundation | **partial** | solution structure, strict build settings, domain model, architecture documents, ADRs, target DB design, design-system specification. Missing: PostgreSQL, Docker, CI pipeline file, design tokens in code. |
| 2. Identity and organisation | not started | schema designed; no code |
| 3. Licensing | not started | Ed25519 design documented |
| 4. Data ingestion | **partial** | CSV/XLSX/XLS parsing, header/range detection, type inference, multi-sheet selection, error handling. Missing: async pipeline, storage, checkpoints, retries, persistence, preview UI. |
| 5. Data intelligence | **partial** | profiling, quality scoring, semantic types, metric/dimension detection. Missing: relationship discovery, transformation engine, persisted semantic models. |
| 6. Analytics | **partial** | aggregation engine, derived metrics, dashboard planning, visualisation choice, grounded insights. Missing: chart option generation, anomaly detection, forecasting, DuckDB execution. |
| 7. Frontend product | not started | no web app; design system is specified only |
| 8. Dashboard studio | not started | |
| 9. AI capabilities | not started | architecture decision documented (allowlisted operations) |
| 10. Reporting and collaboration | not started | |
| 11. Enterprise administration | not started | health endpoint only |
| 12. Production hardening | not started | security controls documented as blocking |

## Completed and verified in this delivery

- 35 tests pass across ingestion, inference, profiling, quality, semantics, aggregation, planning,
  insights and statistics.
- `POST /api/v1/imports/analyze` was exercised end to end against `samples/sales-sample.csv`; it
  returned 12 rows, detected date/currency/identifier columns, derived Revenue, Cost, Profit and
  Profit Margin, built five supported sections, and produced five grounded insights.
- Quality methodology and every omission are returned to the caller rather than hidden.

## Deliberate limitations

- The engine is synchronous and in-memory, limited to 250,000 rows.
- Nothing is persisted, so the API is stateless and unauthenticated. This is not a deployable
  security posture.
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

**Milestone 2 + persistence slice**, in this order:

1. PostgreSQL schema and migrations for identity, organisations, datasets, imports, dashboards.
2. Authentication (password + refresh rotation), organisation creation, membership.
3. Tenant resolution and RLS with a cross-tenant test suite.
4. Persist the existing analysis result: dataset, version, columns, profile, quality, dashboard
   draft — wrapping the current pipeline unchanged.
5. Async import job with checkpoints and status endpoint.
6. Only then, licensing and the web application shell.

This order avoids building UI against an unauthenticated, unpersisted API and avoids licence work
before there is an organisation to license.

## Principal risks

| Risk | Impact | Mitigation |
| --- | --- | --- |
| Heuristic inference misclassifies a real-world file | wrong KPIs | strict parsing, explicit rationale, quality warnings; human-readable transformations planned |
| In-memory engine cannot handle enterprise files | product blocked for large customers | row guard now; DuckDB/Parquet stage next |
| Dashboard planning rules produce weak dashboards for narrow datasets | perceived low value | preconditions and recorded omissions; expandable rule set with tests |
| Deploying before auth exists | critical | security document marks it blocking; API is localhost-only |
| Scope pressure to skip tenant tests | data leak | cross-tenant suite is a release gate in the plan |
