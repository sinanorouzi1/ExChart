# ExChart

Intelligent business intelligence for structured data: upload a workbook, get a profiled dataset,
a validated semantic model, and an automatically planned dashboard built only from what the data
can actually support.

## Status (honest)

This repository currently contains **Milestone 1 (foundation) plus the analytical core of
Milestone 4-6**. It is not yet a shippable product, and nothing here should be deployed publicly.

| Area | State |
| --- | --- |
| Ingestion: CSV, XLSX, XLS (multi-worksheet, header/range detection, strict type inference) | Implemented, tested |
| Data profiling (numeric, temporal, categorical, identifier) and quality scoring | Implemented, tested |
| Semantic model (validated metrics, derived profit/margin, dimensions) | Implemented, tested |
| Aggregation engine, automatic dashboard planning, grounded insights | Implemented, tested |
| HTTP API for workbook analysis | Implemented, exercised end-to-end |
| Identity, organisations, RBAC, multi-tenancy | **Not started** |
| PostgreSQL persistence, DuckDB/Parquet analytical store, background import jobs | **Not started** (in-memory only) |
| Licensing, reporting, AI assistant, collaboration, admin UI | **Not started** |
| Web application (Next.js, design system, dashboards, studio) | **Not started** |

The API has no authentication, so it is a development surface only. See
[docs/ROADMAP_AND_STATUS.md](docs/ROADMAP_AND_STATUS.md) for the milestone ledger and
[docs/SECURITY.md](docs/SECURITY.md) for the controls required before any deployment.

## Quick start

Requires the .NET 9 SDK. No database is needed for the current analysis endpoint.

```bash
dotnet build ExChart.sln
dotnet test ExChart.sln
dotnet run --project src/ExChart.Api --urls http://127.0.0.1:5099
```

Analyse a workbook:

```bash
curl -F 'file=@samples/sales-sample.csv' http://127.0.0.1:5099/api/v1/imports/analyze
```

The response includes the column profiles, the data-quality score with its methodology, the
semantic model, the dashboard plan, and insights derived from computed aggregates.

## Repository layout

```
src/ExChart.Domain/        Framework-free domain model (profiles, semantic model, dashboard plan)
src/ExChart.Analytics/     Ingestion, inference, profiling, semantics, aggregation, planning
src/ExChart.Api/           ASP.NET Core minimal API host
tests/ExChart.Analytics.Tests/  xUnit tests over real CSV/XLSX inputs
samples/                   Sample data
docs/                      Architecture, data processing, API, security and status documents
```

## Documentation

- [Architecture](docs/ARCHITECTURE.md) and [decisions](docs/ARCHITECTURE_DECISIONS.md)
- [Data processing rules](docs/DATA_PROCESSING.md) and [analytics engine](docs/ANALYTICS_ENGINE.md)
- [API](docs/API_DOCUMENTATION.md), [security](docs/SECURITY.md), [licensing](docs/LICENSING.md)
- [Testing](docs/TESTING.md), [development guide](docs/DEVELOPMENT_GUIDE.md)
- [Target database design](docs/DATABASE_DESIGN.md), [ER diagram](docs/ER_DIAGRAM.md)
- [Design system specification](docs/DESIGN_SYSTEM.md), [deployment](docs/DEPLOYMENT.md)
- [Roadmap and status](docs/ROADMAP_AND_STATUS.md)

## Principles this build follows

- Analytical correctness before visual appearance: no chart, KPI or insight exists without a
  computed aggregate behind it.
- Values are never guessed. Ambiguous numbers and dates stay text, with the reason recorded.
- Uploaded workbooks are untrusted input: macros and formulas are never executed.
- Dashboard sections are omitted with an explicit reason when the data cannot support them.
