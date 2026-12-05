# Architecture decisions

Each record states the context, the decision, and what it costs. Decisions marked *accepted* are
in force for the current code; *proposed* ones describe target work.

## ADR-001 Modular monolith before services

**Accepted.** The product is a single deployable API plus one worker, organised by module with
explicit contracts. Context: the analytical core shares a schema and is CPU-bound; a service
split would add distributed consistency problems with no measured benefit.

Consequence: modules must not reach into each other's tables. When a module needs another's data
it calls a contract, not a repository. Extract a service only when an independent scaling or
isolation requirement is measured.

## ADR-002 .NET 9 + PostgreSQL for the transactional core

**Accepted.** ASP.NET Core provides the required OpenAPI, auth, hosting and observability support.
PostgreSQL provides constraints, JSONB where genuinely useful, full-text search and Row-Level
Security for defence-in-depth tenancy.

Consequence: SQL Server-specific features are unavailable; migrations are EF Core migrations.

## ADR-003 DuckDB/Parquet for analytical execution

**Proposed.** Row-oriented EF Core queries must not answer dashboard aggregations. Imported tables
will be materialised as Parquet and queried through DuckDB with an allowlisted operation model.
The semantic layer compiles metrics to structured operations, never to model-authored SQL.

Consequence: two storage representations (transactional metadata in PostgreSQL, columnar data in
Parquet) and a defined lifecycle for keeping them consistent.

## ADR-004 Strict value coercion instead of guessing

**Accepted.** `ValueCoercion` accepts only unambiguous formats: invariant decimals, true thousands
separators, currencies as symbols, percentages converted to fractions, ISO-shaped dates. Values
such as `1,23` or `01/02/2024` remain text and the reason is recorded.

Rationale: a wrong type silently changes every downstream number. Text plus a quality warning is
recoverable; a wrong sum is not.

Consequence: some genuinely numeric columns in localised files stay text until an explicit,
transparent transformation is offered.

## ADR-005 Explicit quality methodology

**Accepted.** The score is `100` minus fixed, capped penalties for missing cells (weight 40),
duplicate rows (weight 20), single-value columns (2 each, cap 10), mixed-format columns (3 each,
cap 12) and empty columns (4 each, cap 12), clamped to 0-100. Every deduction is returned with the
measured value that produced it.

Rationale: a quality score without a disclosed method is decoration. The formula is deliberately
simple enough to audit and will be versioned if it changes.

## ADR-006 Metrics are structured, not text

**Accepted.** Derived metrics use `MetricExpression` (operator plus metric references), so
circular references and division by zero are handled structurally. `Divide` returns empty when the
denominator is zero or missing.

Consequence: no user-authored SQL and no formula parser in the current build. A future expression
language must compile to this same structure.

## ADR-007 Empty values stay empty

**Accepted.** Aggregations return `null` when there is nothing to aggregate, and KPIs with no
value are not rendered. Missing data is never presented as zero.

## ADR-008 Dashboard sections require preconditions

**Accepted.** A trend section requires a date column spanning at least two months; a donut
requires at most eight non-negative groups; a breakdown requires at least two groups. When a
precondition fails, the planner records the reason in `OmittedSections`.

Consequence: the generated dashboard looks different per dataset, which is the product point.
It also means narrow datasets legitimately produce sparse dashboards.

## ADR-009 In-memory engine first, explicit row limit

**Accepted for this milestone.** The first engine is in-memory with a hard 250,000-row guard. This
delivers a testable, correct core without committing to a storage design prematurely.

Consequence: large files are rejected with an actionable message until the columnar stage lands.

## ADR-010 Perpetual licensing with asymmetric signatures

**Proposed.** Licences are signed documents verified with an embedded public key; the private key
never ships. Offline validation is supported, and temporary licensing-server outages must not
disable access for a valid perpetual licence. Entitlements are attributes of the licence, not
subscription state.

Consequence: revocation depends on a signed revocation list with a grace window, documented in
`LICENSING.md`.

## ADR-011 Tenant identity from the token, never the request body

**Proposed.** The organisation is resolved server-side from the authenticated principal. Every
tenant-owned query is scoped by that resolved organisation, with RLS as defence in depth, plus
cross-tenant tests as a required suite.

Consequence: no endpoint accepts an organisation id as authority for access.

## ADR-012 AI operates through the analytics engine

**Proposed.** The assistant selects from allowlisted analytical operations, the engine computes the
result, and only then is the model asked to explain it. A model may never emit SQL or numbers that
the engine did not produce.

Consequence: assistant capabilities are bounded by the operation catalogue, which is the intended
safety property.
