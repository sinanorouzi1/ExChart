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
                       |  rate limits, problem details |  API: analysis only today
                       +---+---------+---------+-------+
                           |         |         |
          +----------------v+  +-----v------+  +v--------------------+
          | Identity &      |  | Import /   |  | Analytics &         |
          | Organisation    |  | Dataset    |  | Semantic layer      |
          | *design*        |  | *partial*  |  | *implemented core*  |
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
| 1 | Identity | Accounts, sessions, MFA, OIDC | not started |
| 2 | Organisations | Tenants, membership, invitations | schema + persistence implemented; invitations and API not started |
| 3 | RBAC | Roles, permissions, policy enforcement | membership role persisted; enforcement not started |
| 4 | Tenancy | Tenant resolution and isolation | query filters + scoped repositories implemented and tested; principal-based resolution and RLS pending |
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

The HTTP request path remains design because authentication does not exist yet:

1. Client uploads to `POST /api/v1/imports`, authenticated and authorised against the organisation.
2. The API validates size/type, streams the file to object storage under a random key, and writes
   an `ImportJob` row in `pending` state (idempotency key honoured).
3. A worker claims the job, stores a checkpoint per stage, runs the same pure pipeline, and writes
   dataset metadata, profiles and a generated dashboard draft transactionally.
4. Progress and terminal state are observable via `GET /api/v1/imports/{id}/status`; retries are
   idempotent per stage.
5. Temporary files are removed after success or terminal failure.

## 6. Non-goals for the current milestone

- No public deployment of the API.
- No persisted dashboards or datasets.
- No AI calls and no model-generated SQL.
- No claim of ISO 27001, SOC 2 or similar certification.
