# Development guide

## Prerequisites

- .NET 9 SDK (the repository targets `net9.0` via `Directory.Build.props`).
- PostgreSQL 16 for persistence work and for the persistence tests.
- Node.js 20+ for the Next.js web application in `web/`.
- Optional: Docker with the Compose plugin to run the whole stack in containers
  (`docker compose up --build`; see [DEPLOYMENT.md](DEPLOYMENT.md)). Not required for local work.

## Commands

```bash
dotnet restore ExChart.sln
dotnet build ExChart.sln
dotnet test ExChart.sln
dotnet run --project src/ExChart.Api --urls http://127.0.0.1:5099

# persistence: apply migrations, then run integration and API tests against a real server
export EXCHART_POSTGRES='Host=127.0.0.1;Port=5432;Database=exchart;Username=postgres'
dotnet ef database update --project src/ExChart.Infrastructure --startup-project src/ExChart.Infrastructure
export EXCHART_TEST_POSTGRES='Host=127.0.0.1;Port=5432;Database=postgres;Username=postgres'
dotnet test tests/ExChart.Persistence.Tests
dotnet test tests/ExChart.Api.Tests

# run with authentication (outside Development the signing key is mandatory)
export ConnectionStrings__Postgres="$EXCHART_POSTGRES"
export Auth__SigningKey='at-least-32-characters-for-local-development'
dotnet run --project src/ExChart.Api --urls http://127.0.0.1:5099

# web app: proxies /api to EXCHART_API_URL (default http://127.0.0.1:5099)
cd web
npm install
npm run dev          # http://localhost:3000
npm run typecheck
npm run build

# add a migration after changing the model
dotnet ef migrations add <Name> --project src/ExChart.Infrastructure --startup-project src/ExChart.Infrastructure
dotnet ef migrations has-pending-model-changes --project src/ExChart.Infrastructure --startup-project src/ExChart.Infrastructure
```

## Project layout

| Project | Rules |
| --- | --- |
| `src/ExChart.Domain` | No packages, no I/O. Records and enums only. |
| `src/ExChart.Analytics` | Pure stages; may read Excel packages; no persistence, no HTTP. |
| `src/ExChart.Infrastructure` | EF Core/PostgreSQL, tenancy, repositories and import persistence. Must not contain analytical rules. |
| `src/ExChart.Api` | Transport and composition only; no analytical logic. |
| `web/` | Next.js app; talks to the API only through `/api` (rewritten to the API origin). |
| `tests/...` | Behavioural tests over real inputs. |

Dependencies point inward: Api -> Analytics -> Domain. Never reference Api from Analytics.

## Conventions

- Nullable enabled, warnings are errors, analyzers enabled at `latest-recommended`. Suppress a rule
  only with a comment explaining why (see `.editorconfig` for the four justified exemptions).
- File-scoped namespaces, records for contracts, `IReadOnlyList` at boundaries.
- Public analytical contracts live in Domain; stage inputs/outputs live beside the stage.
- Every new inference, metric, aggregation, planning or scoring rule needs a test that pins its
  exact output, including the negative case (what must NOT be produced).
- Never mutate source values. Transformations are explicit, recorded, and reversible.
- Missing values propagate as empty, never as zero.

## Tenant rules (mandatory)

- Resolve the organisation from the validated principal only; never accept it from a request field.
- Every tenant-owned entity implements `ITenantEntity` and carries `OrganizationId`; the context
  applies the query filter automatically.
- Reads go through tenant-scoped repositories. Do not query `DbContext.DbSet` directly outside
  repositories or the import service.
- Writes must pass `EnsureOwnedByCurrentTenant`; never construct a row for another organisation.
- Add a cross-tenant test in `tests/ExChart.Persistence.Tests` for every new tenant-owned table.
- Every table with `organization_id` must be added to `TenantTables` in the RLS migration so it
  gets the `tenant_isolation` policy. Identity bootstrap tables are the only documented exception.
- The interceptor publishes `app.organization_id` before every command. Do not query tenant tables
  from a context whose tenant cannot be resolved and expect rows.
- GUID keys are application-generated; keep `ValueGeneratedNever` so new children of an existing
  aggregate are inserted, not updated.

## Auth and endpoint rules

- Read the tenant only from the validated `org` claim; never accept an organisation id from a body,
  query or header. The API re-checks membership in the database on every authenticated request.
- Every new data endpoint must declare `AuthPolicies.DataRead` or `DataWrite`, and needs an
  anonymous-401 plus insufficient-role-403 test in `tests/ExChart.Api.Tests`.
- Add a member's role to `AuthPolicies` deliberately; do not infer permissions in endpoint code.
- Never log or return access/refresh tokens. Refresh tokens are stored hashed and rotate; keep
  reuse detection intact.
- Authentication configuration lives under `Auth`; the signing key must come from the secret store
  and be at least 32 characters.

## Adding a type inference rule

1. Add the parse attempt in `TypeInference` in the documented precedence order.
2. Record a rationale string with counts; ambiguity must fall through to text.
3. Add tests for the positive case, the ambiguous case, and a near-miss column that must stay text.

## Adding a metric rule

1. Add the name vocabulary to `SemanticHints` (do not inline string checks elsewhere).
2. Decide the aggregation in `SemanticModelBuilder`, with a rationale and confidence.
3. Make sure identifiers are never summed, percentages are never summed, and derived metrics use
   `MetricExpression` rather than computed strings.
4. Add exact-value tests for the aggregate and its group-level behavior.

## Adding a chart or section

1. State the analytical question and the precondition in `DashboardPlanner`.
2. If the precondition fails, append the reason to `OmittedSections` — never emit a decorative chart.
3. Add a test that asserts both the inclusion and a case where it is omitted with a reason.

## Diagnostics

The API response is the diagnostic surface: `warnings`, per-column `rationale`/`typeConfidence`,
`issues` with codes, `quality.methodology`, and `omittedSections` explain every decision. When a
dataset looks wrong, start from those fields rather than instrumenting parsers.

## Current technical debt (tracked, intentional)

- In-memory execution caps at 250,000 rows.
- Persistence is synchronous inside the request path; the worker and checkpoints are not built.
- RLS covers tenant data (17 tables) but not the identity bootstrap tables, and is bypassed when the
  application connects as a superuser or table owner; deployments need a dedicated role.
- `IEmailSender` only logs messages; no transactional provider is configured, and verification is
  not required to sign in.
- Authentication has no MFA or audit log.
- Dashboard widget values are frozen per version; filters are not executed and row-level facts are
  not stored.
- The web app stores tokens in `localStorage`; cookie-based sessions with CSRF protection are
  required before production hosting.
- The web UI has not been through a browser-based visual or accessibility review.
