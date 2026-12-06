# API documentation

Status: one endpoint exists. It is a development surface with **no authentication**; do not expose
it beyond localhost. Persistence is implemented in `WorkbookImportService` and registered when
`ConnectionStrings:Postgres` is configured, but no persistence endpoint is exposed until a signed-in
principal can establish a tenant and user. The full versioned surface is listed as design at the end.

## Conventions

- Base path `/api/v1`, JSON responses, enums serialised as strings.
- Errors use RFC 9457 Problem Details via `AddProblemDetails`.
- Timestamps are ISO 8601 UTC.
- No endpoint exposes persistence entities; the current endpoint returns analytical contracts and
  planned endpoints will return dedicated DTOs.

## 1. Health

`GET /api/v1/health` -> `200`

```json
{ "status": "healthy", "utc": "2026-12-05T21:42:58+00:00" }
```

## 2. Analyse a workbook

`POST /api/v1/imports/analyze` — `multipart/form-data`

| Field | Required | Meaning |
| --- | --- | --- |
| `file` | yes | `.csv`, `.xlsx`, `.xlsm` or `.xls`, up to 64 MiB and 250,000 data rows |
| `sheet` | no | worksheet name; defaults to the sheet with the most rows |

The request is analysed synchronously and nothing is persisted. The response is the complete
`AnalysisResult`:

```jsonc
{
  "fileName": "sales-sample.csv",
  "sheetNames": ["sales-sample"],
  "selectedSheet": "sales-sample",
  "profile": {
    "sheetName": "sales-sample",
    "rowCount": 12,
    "columnCount": 10,
    "duplicateRowCount": 0,
    "columns": [
      {
        "name": "Revenue",
        "index": 6,
        "dataType": "Integer",
        "semanticType": "Currency",
        "nonNullCount": 12,
        "nullCount": 0,
        "distinctCount": 12,
        "topValues": [],
        "numeric": { "count": 12, "min": 392, "max": 1875, "sum": 12661, "mean": 1055.08,
                     "median": 966, "standardDeviation": 459.9, "p25": 798, "p75": 1373.25,
                     "outlierCount": 0 },
        "temporal": null,
        "sampleValues": ["$588.00", "$392.00"],
        "typeConfidence": 1
      }
    ],
    "issues": [],
    "quality": { "score": 100, "methodology": ["Missing cells: 0.0% ...", "..."] }
  },
  "semanticModel": {
    "datasetId": "sales-sample",
    "metrics": [
      { "id": "metric:revenue:sum", "name": "Revenue", "aggregation": "Sum",
        "sourceColumn": "Revenue", "format": "currency", "confidence": 0.95,
        "rationale": "...", "expression": null, "isCalculated": false }
    ],
    "dimensions": [
      { "id": "dim:orderdate", "name": "OrderDate", "column": "OrderDate",
        "kind": "Temporal", "cardinality": 12 }
    ],
    "generatedAt": "2026-12-05T21:43:00+00:00"
  },
  "dashboard": {
    "id": "dashboard:sales-sample",
    "title": "sales-sample",
    "subtitle": "Generated from 12 rows and 10 columns on 2026-12-05.",
    "primaryTemporalDimensionId": "dim:orderdate",
    "filters": [ { "id": "filter-date", "control": "date-range", "isGlobal": true } ],
    "sections": [
      { "id": "section-overview", "title": "Executive overview",
        "widgets": [ { "id": "kpi-revenue", "title": "Revenue", "kind": "Kpi",
                       "metricIds": ["metric:revenue:sum"], "dimensionId": null } ] }
    ],
    "insights": [ { "title": "Strongest month", "detail": "...", "severity": "Information" } ],
    "omittedSections": ["Anomaly detection and forecasting are not included in this build."],
    "generatedAt": "2026-12-05T21:43:00+00:00"
  },
  "warnings": [],
  "generatedAt": "2026-12-05T21:43:00+00:00"
}
```

The example is abbreviated; the real payload contains every column and every issue.

### Errors

| Status | Cause |
| --- | --- |
| 400 | missing or empty `file` field |
| 415 | not `multipart/form-data` |
| 422 | unreadable workbook, unsupported signature, unknown `sheet`, or row limit exceeded |
| 500 | unexpected failure (generic Problem Details; no internals leaked) |

## 3. Planned surface (design, not implemented)

Authentication: `/auth/sessions`, `/auth/refresh`, `/auth/oidc/{provider}`.
Organisations and RBAC: `/organizations`, `/organizations/{id}/members`, `/roles`.
Datasets and imports: `/datasets`, `/datasets/{id}/worksheets`, `/profile`, `/quality`,
`/imports`, `/imports/{id}/status`, `/imports/{id}/cancel`.
Analytics: `/analytics/query`, `/metrics`, `/semantic-models`.
Dashboards: `/dashboards`, `/{id}/widgets`, `/{id}/publish`, `/{id}/versions`.
Reporting: `/reports`, `/{id}/export`, `/schedules`.
Assistant: `/assistant/conversations`, `/{id}/messages`.
Administration: `/admin/jobs`, `/admin/health`, `/admin/licenses`, `/admin/audit`.

All will use cursor or page+size pagination, explicit filter and sort parameters, validation
Problem Details with field errors, and idempotency keys on mutating imports, exports and publishes.
