# Data processing

Everything here describes behavior that is implemented and covered by tests. Uploaded workbooks
are treated as untrusted: only cell values are read, macros are never executed, and formulas are
never evaluated or trusted.

## 1. Supported inputs

| Format | Detection | Notes |
| --- | --- | --- |
| `.csv` | extension, or content that is not ZIP/OLE | delimiter detected among `,` `;` tab `|`; RFC 4180 quoting; UTF-8 with BOM detection |
| `.xlsx` / `.xlsm` | PK ZIP signature | all worksheets read; cached values only |
| `.xls` | OLE compound signature | legacy BIFF read via ExcelDataReader |

Extension is checked against the file signature. A `.xlsx` that is not a workbook is rejected with
an explicit message instead of being parsed as CSV.

Limits: request body 64 MiB (API), 250,000 data rows (`AnalysisPipeline.MaxRowsInMemory`). A file
above the row limit is rejected with its actual row count; it is not partially imported.

## 2. CSV parsing

- Quotes may contain delimiters, newlines and doubled quotes (`""`).
- An unterminated quoted value is an error; the importer never silently repairs it.
- Every row is padded to the widest row so inference never sees ragged data.
- Blank fields become `null`; whitespace-only fields become `null`.

## 3. Header and range detection

`TableDetector` searches the first 20 rows for a header candidate and scores each with:

```
score = 0.40 * share of cells that are text
      + 0.30 * type consistency of the six rows below
      + 0.20 * header-name uniqueness
      + 0.10 * coverage (at least 60% of the detected width is non-blank)
```

A row with fewer than half text cells is never a header. A candidate is accepted at `score >= 0.60`;
below that the importer uses `Column 1..N` and treats the first row as data, and says so. A workbook
with only one row of text is treated as a header with no data. Duplicate header names are renamed
`Value`, `Value (2)`, ... so names stay unique. Trailing empty columns are trimmed and empty rows
skipped; each action is recorded in `Warnings`.

## 4. Type inference

Each column is classified in this order, using every non-blank cell:

1. **Boolean** — only `true/false/yes/no` (numbers such as `1/0` stay numeric).
2. **Integer / Decimal** — all values parse as numbers.
3. **Date / DateTime** — all values parse as dates.
4. **Text** — otherwise.

Number parsing rules:

- Invariant culture only; no locale guessing.
- A leading or trailing currency symbol is removed: `$ € £ ¥ ₹ ₽ ₩ R$ CHF kr`.
- `12%` becomes `0.12` and is recorded as a percentage trait.
- `(500.25)` becomes `-500.25`.
- Commas are accepted only as true thousands separators (`1,234`, `1,234.56`, `12,345,678`).
  `1,23` and `1,2345` stay text.
- Values with leading zeros (`007`) stay text so identifiers are not altered.
- If any value fails, the column is text and the near-misses are counted.

Date parsing rules:

- Strings must be at least six characters, contain a separator (`-`, `/`, `.` or `:`), and not be
  all digits.
- Parsing uses invariant culture with `AssumeUniversal`. Ambiguous day/month orders are not guessed.
- Excel date cells are read as their typed value, not as a number.

`TypeConfidence` is defined as the share of non-blank cells conforming to the chosen type, so it
has a literal meaning.

## 5. Profiling

Per column: non-null count, null share, distinct count, five most frequent values (text/boolean),
numeric summary (count, min, max, sum, mean, median, sample standard deviation, P25, P75, IQR
outlier count) or temporal summary (earliest, latest, distinct days, span), and five sample values.

Dataset level: row count, column count, exact duplicate rows (canonical row hash), and quality
issues. Percentiles use linear interpolation (Excel `PERCENTILE.INC`); standard deviation is the
sample form (n-1).

## 6. Quality score

```
score = 100
      - 40 * (missing cells / total cells)
      - 20 * (duplicate rows / rows)
      - min(10, 2 * single-value columns)
      - min(12, 3 * mixed-format text columns)
      - min(12, 4 * empty columns)
clamped to 0..100, rounded half away from zero
```

The response returns every term with the measured value that produced it. Issues are emitted with
codes (`COLUMN_EMPTY`, `COLUMN_MISSING`, `COLUMN_CONSTANT`, `IDENTIFIER_REPEATS` (info: an entity key
repeating across rows is a normal many-to-one relationship), `IDENTIFIER_NOT_UNIQUE`,
`COLUMN_MIXED_FORMATS`, `COLUMN_OUTLIERS`, `DUPLICATE_ROWS`, `NO_MEASURES`, `NO_TEMPORAL_DATA`),
a severity, and the affected column where applicable. Source data is never modified.

## 7. Failure behavior

- Unreadable or unsupported files: `422` with an actionable message.
- Unknown requested worksheet: `422` listing the available sheets.
- Header-only workbooks: succeed with zero rows and a warning.
- Nothing is persisted, so there is no partial state to clean up in this milestone. The worker
  milestone adds checkpoints, retry and temporary-file cleanup.
