# ExChart

Intelligent business intelligence for structured data: upload a workbook, get a profiled dataset,
a validated semantic model, and an automatically planned dashboard built only from what the data
can actually support.

## Status (honest)

This repository contains **Milestone 1 (foundation), the analytical core of Milestones 4-6, the
persistence layer, the identity/tenancy surface of Milestone 2, Row-Level Security, dashboard
versioning and the first Next.js web application**. It is not yet a shippable product: email is
logged rather than delivered, and nothing here should be deployed publicly.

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
| Password authentication, JWT access tokens, rotating refresh tokens with reuse detection, lockout | Implemented, tested |
| Tenant resolution from the validated token, per-request membership check, role policies | Implemented, tested |
| HTTP endpoints for imports, datasets, dashboards and dashboard revisions (bearer token required) | Implemented, exercised live |
| Row-Level Security on 17 tenant tables plus a per-command session interceptor | Implemented, tested against a non-superuser role |
| Email verification, password reset, member administration, invitations, password change, rate limiting, refresh-token cleanup | Implemented, tested |
| MFA, audit log | **Not started** |
| Dashboard computed values, editing, publishing and immutable version snapshots | Implemented, tested |
| Next.js web application: auth, verification, reset, imports, datasets, dashboards with charts, team | Implemented, production build passes |
| Docker images (multi-stage API, one-shot migration job, Next.js standalone) and a Compose stack | Implemented; publish/build verified, images not built in this environment |
| DuckDB/Parquet analytical store, background import workers | **Not started** (in-memory engine today) |
| Licensing, reporting, AI assistant, collaboration, admin console | **Not started** |

Email verification and password reset exist, but `IEmailSender`'s default implementation only logs
the message: no provider is configured, so links do not leave the server. See
[docs/STATUS.md](docs/STATUS.md) for what is done, what remains and the next steps, and
[docs/SECURITY.md](docs/SECURITY.md) for the controls required before any deployment.

## Quick start

Requires the .NET 9 SDK. Workbook analysis works without a database; accounts, imports and
dashboards need PostgreSQL and a signing key.

```bash
dotnet build ExChart.sln
dotnet test ExChart.sln

# apply migrations, then run with persistence and authentication
export EXCHART_POSTGRES='Host=127.0.0.1;Port=5432;Database=exchart;Username=postgres'
dotnet ef database update --project src/ExChart.Infrastructure --startup-project src/ExChart.Infrastructure
export ConnectionStrings__Postgres="$EXCHART_POSTGRES"
export Auth__SigningKey='change-me-at-least-32-characters-long-key'
export App__PublicUrl='http://localhost:3000'
dotnet run --project src/ExChart.Api --urls http://127.0.0.1:5099

# web app (proxies /api to http://127.0.0.1:5099)
cd web && npm install && npm run dev
```

### Docker Compose

Run the whole stack — PostgreSQL, the migration job, the API and the web app — in containers:

```bash
cp .env.example .env   # set AUTH_SIGNING_KEY (32+ characters) and POSTGRES_PASSWORD
docker compose up --build -d
```

Open <http://localhost:3000>. Only the web port is published on all interfaces; PostgreSQL and the
API are bound to localhost and reached over the Compose network. The stack has no TLS, no worker and
no object storage yet, so keep it behind a reverse proxy. See
[docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) for services, operations, configuration and the exact
verification status.

`Auth__SigningKey` is mandatory outside Development. In Development an ephemeral key is generated
and logged, but tokens then do not survive a restart.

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

Register, import and read the result:

```bash
curl -X POST http://127.0.0.1:5099/api/v1/auth/register \
  -H 'Content-Type: application/json' \
  -d '{"email":"owner@example.test","displayName":"Owner","password":"Correct-Horse-Battery-9","organizationName":"Acme","organizationSlug":"acme"}'
# copy accessToken, then:
curl -H "Authorization: Bearer $TOKEN" -F 'file=@samples/sales-sample.csv' \
  http://127.0.0.1:5099/api/v1/imports
```

Stateless analysis without an account remains available at
`POST /api/v1/imports/analyze`:

The response includes the column profiles, the data-quality score with its methodology, the
semantic model, the dashboard plan, and insights derived from computed aggregates.

## Repository layout

```
src/ExChart.Domain/            Framework-free domain model (profiles, semantic model, dashboard plan, persistence entities)
src/ExChart.Analytics/         Ingestion, inference, profiling, semantics, aggregation, planning
src/ExChart.Infrastructure/    EF Core + PostgreSQL, tenant filters, repositories, import persistence
src/ExChart.Api/               ASP.NET Core minimal API host
web/                           Next.js 15 web application (dashboard viewer, imports, team)
tests/ExChart.Analytics.Tests/     xUnit tests over real CSV/XLSX inputs
tests/ExChart.Persistence.Tests/   PostgreSQL integration and cross-tenant isolation tests
tests/ExChart.Api.Tests/           HTTP auth, tenancy and endpoint tests against the real host
tests/ExChart.TestSupport/         throwaway PostgreSQL database fixture
samples/                       Sample data
docs/                          Architecture, data processing, API, security and status documents
```

## Documentation

- [Architecture](docs/ARCHITECTURE.md) and [decisions](docs/ARCHITECTURE_DECISIONS.md)
- [Data processing rules](docs/DATA_PROCESSING.md) and [analytics engine](docs/ANALYTICS_ENGINE.md)
- [API](docs/API_DOCUMENTATION.md), [security](docs/SECURITY.md), [licensing](docs/LICENSING.md)
- [Delivery status](docs/STATUS.md), [testing](docs/TESTING.md), [development guide](docs/DEVELOPMENT_GUIDE.md)
- [Target database design](docs/DATABASE_DESIGN.md), [ER diagram](docs/ER_DIAGRAM.md)
- [Design system specification](docs/DESIGN_SYSTEM.md), [deployment](docs/DEPLOYMENT.md)
- [Roadmap and status](docs/ROADMAP_AND_STATUS.md)

## Principles this build follows

- Analytical correctness before visual appearance: no chart, KPI or insight exists without a
  computed aggregate behind it.
- Values are never guessed. Ambiguous numbers and dates stay text, with the reason recorded.
- Uploaded workbooks are untrusted input: macros and formulas are never executed.
- Dashboard sections are omitted with an explicit reason when the data cannot support them.
