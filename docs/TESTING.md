# Testing

## Running

```bash
dotnet test ExChart.sln
```

67 tests currently pass: 35 analytics, 12 persistence/isolation and 20 API tests. The analytics
tests run against real CSV text and real XLSX files generated with ClosedXML; nothing is mocked at
the ingestion, inference, profiling, aggregation or planning layers. Persistence and API tests run
against a real PostgreSQL database created from the checked-in migrations, and the API tests boot
the real host with `WebApplicationFactory`.

```bash
export EXCHART_TEST_POSTGRES='Host=127.0.0.1;Port=5432;Database=postgres;Username=postgres'
dotnet test tests/ExChart.Persistence.Tests
```

## What is covered

**CSV end to end (11 tests)** — header/type inference, totals and means, currency parsing, derived
profit and margin, distinct customer counts, dimension exclusion of identifiers, per-group
aggregation, monthly series ordering, dashboard sections and filters, insight values, quality score,
empty workbooks, rejected non-workbooks, unknown worksheet names.

**Inference and detection edge cases (11 tests)** — currency symbols with parentheses and thousands
separators, percentage normalization to fractions, ambiguous grouping left as text, leading-zero
identifiers preserved, boolean vocabulary versus numeric flags, mixed date formats flagged, a title
row above the header, synthetic names for headerless grids, duplicate header renaming, quoted
commas and doubled quotes, semicolon-delimited input.

**Excel ingestion (3 tests)** — multi-sheet selection, typed dates and decimals, selection by
worksheet name, duplicate-row detection.

**Quality and planning (7 tests)** — duplicate and missing penalties, repeating entity keys reported
as informational, omission of time-series without dates, omission of KPI/financial sections without
measures, numeric identifiers counted not summed, negative values still summed, empty measures not
reported as KPI values.

**Statistics (3 tests)** — median for odd/even counts, interpolated percentiles, sample standard
deviation.

**Persistence and isolation (12 tests)** — a full import writes the version, 7 columns with typed
statistics, 6 metrics, 3 dimensions and a 5-section dashboard draft transactionally; persisted
metric keys and section counts match the pipeline output exactly; widget order and metric
references survive; idempotency keys reuse a completed import; re-importing into a dataset produces
version 2; a failed import records a failed job and no version; datasets, dashboards and import jobs
are scoped to the active organisation; a cross-organisation write is rejected; importing into
another organisation's dataset is rejected; an unresolved tenant sees nothing and cannot import; the
query filter is per-context, not pinned by model caching.

**API, authentication and tenancy (20 tests)** — registration creates an owner session; `/me`
returns the tenant from the token; five wrong passwords lock the account and the sixth attempt
returns 423 with `account_locked`; refresh rotates the token, replaying the old token revokes the
session and the rotated token stops working; logout revokes the refresh token; refresh tokens are
stored hashed; anonymous data requests get 401; import persists and serves the dataset and
generated dashboard; a second organisation receives 404 for another tenant's dataset, dashboard and
import job; a viewer cannot import (403); repeated idempotency keys reuse the import; re-importing
into an existing dataset creates version 2; creating and switching organisation scopes data and
lists both memberships; a malformed workbook returns 422; the password hasher round-trips, salts
and rejects malformed hashes.

## Assertions that pin analytical meaning

- Revenue total `7000`, cost `4050`, profit `2950`, margin `2950/7000`, four distinct customers.
- Monthly sales `1800 / 2300 / 2900`; North `3600`, East `2000`, South `1400`.
- Concentration insight states `51%`; month-over-month states `+26.1%`.
- Quality score `87` for the duplicate+missing fixture, `100` for the clean fixture.

These are exact-value assertions on purpose: a refactor that changes arithmetic must fail loudly.

## Known gaps

- No API-level integration tests (the endpoint is exercised manually with `curl` during
  development).
- No Row-Level Security tests because RLS is not enabled; isolation is tested at the repository,
  query-filter and HTTP level against a real database.
- No rate-limiting, token-cleanup or email-verification tests because those features do not exist
  yet.
- No cross-tenant, authorization, licensing, or upload-abuse tests, because those subsystems do not
  exist yet. They become mandatory with Milestones 2-3.
- No performance or large-file tests; the in-memory limit is enforced but throughput is unmeasured.
- No browser end-to-end tests; there is no web application yet.
- Legacy `.xls` reading is implemented through ExcelDataReader but not covered by a test, because
  producing a BIFF fixture would require an additional writer dependency.

## Test data

Fixtures live in the test project as literals and ClosedXML-generated workbooks, plus
`samples/sales-sample.csv` for manual API checks. No customer data is used.
