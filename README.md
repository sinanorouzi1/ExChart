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
| PostgreSQL persistence with EF Core migrations (users, organisations, members, datasets, versions, columns, profiles, quality, metrics, dimensions, import jobs, dashboards) | Implemented, migration applied and tested |
| Tenant-scoped repositories with EF query filters and cross-tenant isolation tests | Implemented, tested |
| Persisting analysis results (dataset version + generated dashboard in one transaction) | Implemented, tested |
| Identity provider, authentication, RBAC enforcement, Row-Level Security | **Not started** (tables and repositories exist; no sign-in yet) |
| DuckDB/Parquet analytical store, background import workers | **Not started** (in-memory engine today) |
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

Persistence tests need a PostgreSQL server. Point them at one or use the documented local
instance:

```bash
# schema is created from the checked-in migration by the test fixture
export EXCHART_TEST_POSTGRES='Host=127.0.0.1;Port=5432;Database=postgres;Username=postgres'
dotnet test tests/ExChart.Persistence.Tests

# apply migrations to a development database
export EXCHART_POSTGRES='Host=127.0.0.1;Port=5432;Database=exchart;Username=postgres'
dotnet ef database update --project src/ExChart.Infrastructure --startup-project src/ExChart.Infrastructure
```

Analyse a workbook:

```bash
curl -F 'file=@samples/sales-sample.csv' http://127.0.0.1:5099/api/v1/imports/analyze
```

The response includes the column profiles, the data-quality score with its methodology, the
semantic model, the dashboard plan, and insights derived from computed aggregates.

## Repository layout

```
src/ExChart.Domain/            Framework-free domain model (profiles, semantic model, dashboard plan, persistence entities)
src/ExChart.Analytics/         Ingestion, inference, profiling, semantics, aggregation, planning
src/ExChart.Infrastructure/    EF Core + PostgreSQL, tenant filters, repositories, import persistence
src/ExChart.Api/               ASP.NET Core minimal API host
tests/ExChart.Analytics.Tests/     xUnit tests over real CSV/XLSX inputs
tests/ExChart.Persistence.Tests/   PostgreSQL integration and cross-tenant isolation tests
samples/                       Sample data
docs/                          Architecture, data processing, API, security and status documents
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
