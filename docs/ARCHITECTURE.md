# Architecture

Status: the boundaries below are the target. Anything marked **implemented** exists in this
repository; anything marked *design* is documented but not built.

## 1. Shape of the system

A modular monolith is the primary application, with separately deployable background workers for
import and report workloads. Microservices are not justified at this stage: the analytical core is
CPU-bound and shares one database schema, and splitting it would add distributed transactions
without a measured scaling benefit.

```
                       +-------------------------------+
                       |  Next.js web app (App Router) |
                       |  design system, dashboard,    |
                       |  studio, admin                |  *design*
                       +---------------+---------------+
                                       | typed REST (v1)
                       +---------------v---------------+
                       |      ExChart.Api (host)       |
                       |  authN/authZ, validation,     |
                       |  tenant resolution, problems  |  API: auth + imports + data
                       +---+---------+---------+-------+
                           |         |         |
          +----------------v+  +-----v------+  +v--------------------+
          | Identity &      |  | Import /   |  | Analytics &         |
          | Organisation    |  | Dataset    |  | Semantic layer      |
          | *implemented*   |  | *implemented* |  | *implemented core*  |
          +--------+--------+  +-----+------+  +----------+----------+
                   |                 |                    |
          +--------v---------+  +----v-----------+  +-----v-----------+
          | PostgreSQL       |  | Object storage |  | DuckDB/Parquet  |
          | (metadata, RLS)  |  | (S3/MinIO)     |  | (columnar)      |
          | *design*         |  | *design*       |  | *design*        |
          +------------------+  +----------------+  +-----------------+
                                       |
                              +--------v---------+
                              | Worker service   |
                              | import/report/AI |  *design*
                              +------------------+
```

## 2. Dependency rule

Dependencies point inward and downward only:

```
Api  ---> Analytics ---> Domain
 |                         ^
 +--> Infrastructure ------+   (EF Core/PostgreSQL, tenancy, repositories; implemented)
```

- `ExChart.Domain` has no framework, I/O or package dependencies. It owns profiles, semantic
  definitions, dashboard plans and insight contracts.
- `ExChart.Analytics` depends on Domain and on the two Excel reader packages. It performs no
  persistence and no authentication.
- `ExChart.Api` composes the engine and owns transport concerns.
- Infrastructure concerns (EF Core, object storage, identity) will reference Domain, never the
  reverse.

## 3. Module catalogue and status

| # | Module | Responsibility | State |
| --- | --- | --- | --- |
| 1 | Identity | Accounts, sessions, MFA, OIDC | password auth, JWT access tokens, rotating refresh sessions implemented; verification, reset, MFA, OIDC pending |
| 2 | Organisations | Tenants, membership, invitations | creation, listing and switching implemented; invitations and member administration pending |
| 3 | RBAC | Roles, permissions, policy enforcement | role claim + read/write policies implemented and denial-tested; per-resource permissions pending |
| 4 | Tenancy | Tenant resolution and isolation | principal-based resolution, membership re-check, query filters and scoped repositories implemented and tested; RLS pending |
| 5 | Licensing | Signed perpetual licences, entitlements | design |
| 6 | Datasets | Dataset metadata and versions | implemented with persistence and versioning |
| 7 | Storage | Object storage and references | design |
| 8 | Ingestion | CSV/XLSX/XLS parsing | implemented |
| 9 | Profiling | Column and dataset statistics | implemented |
| 10 | Data quality | Issues and explainable score | implemented |
| 11 | Transformation | Transparent, reversible transforms | not started |
| 12 | Relationships | Candidate key/relationship discovery | not started |
| 13 | Semantic layer | Metrics, dimensions, expressions | implemented (in-memory) |
| 14 | Statistics | Descriptive statistics | implemented |
| 15 | KPI management | Custom metrics and persistence | design |
| 16 | Visualisation | ECharts option generation | design |
| 17 | Dashboards | Persistence, versions, publishing | generated draft persisted; versioning/publishing pending |
| 18 | Studio | Visual editing | not started |
| 19 | AI assistant | Grounded NL analysis | design |
| 20 | Insights/anomalies | Anomaly detection, forecasting | not started |
| 21 | Reporting | PDF/XLSX/CSV/PNG/SVG export | not started |
| 22 | Collaboration | Comments, sharing, links | not started |
| 23 | Notifications | In-app and email | not started |
| 24 | Audit | Audit log and activity history | design |
| 25 | Administration | Users, orgs, storage, jobs | design |
| 26 | Integrations | Additional connectors | not started |
| 27 | Jobs | Durable background processing | import job records persisted (pending/running/completed/failed); no worker yet |
| 28 | Observability | Logs, traces, metrics, health | partial: health check only |

## 4. Analysis pipeline (implemented)

`AnalysisPipeline.Analyze(stream, fileName, sheetName?)` runs these pure stages:

1. `WorkbookLoader` verifies the file signature and extension, then reads values only (no macros,
   no formula evaluation).
2. Sheet selection uses the requested name, otherwise the sheet with the most rows.
3. `TableDetector` finds the header row and usable range, recording notes and a confidence score.
4. `TypeInference` normalizes every column to `Boolean`, `Integer`, `Decimal`, `Date`,
   `DateTime` or `Text`, with per-column rationale.
5. `DatasetProfiler` computes column statistics, semantic type, duplicates and quality issues.
6. `QualityCalculator` applies the fixed scoring formula and records every deduction.
7. `SemanticModelBuilder` emits validated metrics (including structured derived metrics) and
   dimensions.
8. `AggregationEngine` computes values and grouped/monthly series.
9. `DashboardPlanner` assembles sections whose preconditions hold and records why others were
   omitted; `InsightGenerator` writes findings from those aggregates.

Stages are synchronous and in-memory. Rows above `AnalysisPipeline.MaxRowsInMemory` (250,000) are
rejected rather than risking memory exhaustion. The DuckDB/Parquet stage will replace the
in-memory table while keeping the same stage contracts.

## 5. Persistence (implemented) and planned request path

`WorkbookImportService` wraps the unchanged `AnalysisPipeline`: it records an `ImportJob`, runs the
analysis, then writes the dataset version (columns, top values, quality issues, metrics, dimensions)
and the generated dashboard draft (sections, widgets, metric links, filters, insights) inside one
transaction. Failed imports leave the job `Failed` with a message and no version. Idempotency keys
reuse a completed import; importing into an existing dataset creates the next version.

The implemented HTTP path is:

1. `POST /api/v1/auth/register` or `/login` issues a 15-minute access token and a rotating refresh
   token; membership determines the organisation and role.
2. Every authenticated request resolves the tenant from the token, re-checks membership and applies
   a read or import policy.
3. `POST /api/v1/imports` reads the multipart workbook into memory, honours `Idempotency-Key`, and
   calls `WorkbookImportService` synchronously, returning the dataset version and dashboard ids.
4. `GET /api/v1/datasets/{id}` and `/dashboards/{id}` return tenant-scoped projections.

Still design: object storage, a durable worker that claims an `ImportJob`, per-stage checkpoints,
retries, cancellation (`GET /imports/{id}/status`, `POST /imports/{id}/cancel`) and temporary-file
cleanup.

## 6. Non-goals for the current milestone

- No public deployment of the API.
- No web application, background worker or object storage yet.
- No AI calls and no model-generated SQL.
- No claim of ISO 27001, SOC 2 or similar certification.
