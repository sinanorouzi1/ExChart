# API documentation

Status: analysis, authentication, account lifecycle, organisations, member administration,
imports, datasets, dashboards, dashboard versioning and computed widget values are implemented.
Existing data endpoints require a bearer token; the stateless analysis endpoint remains anonymous.
This is still a development surface: there is no MFA or audit log, and email is logged rather than
delivered. Remaining design-only endpoints are listed at the end.

## Conventions

- Base path `/api/v1`, JSON responses, enums serialised as strings.
- Errors use RFC 9457 Problem Details via `AddProblemDetails`.
- Timestamps are ISO 8601 UTC.
- No endpoint exposes EF entities; analysis returns analytical contracts and the data endpoints
  return dedicated DTOs. Enum values are strings.

## 1. Health

`GET /api/v1/health` -> `200`

```json
{ "status": "healthy", "persistence": true, "utc": "2026-12-05T21:42:58+00:00" }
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

## 3. Authentication

Access tokens are HMAC-SHA256 JWTs valid for 15 minutes and carry `sub`, `email`, `name`, `org`,
`role`, `sid` and `jti`. Refresh tokens are opaque, stored only as SHA-256 hashes, valid for 30 days
and rotated on every use. Reusing a rotated token revokes the whole session.

`POST /api/v1/auth/register` -> `201`

```json
{ "email": "owner@example.test", "displayName": "Owner",
  "password": "Correct-Horse-Battery-9",
  "organizationName": "Acme", "organizationSlug": "acme" }
```

The password must be 12-128 characters. Registration creates the user, the organisation and an
`Owner` membership in one transaction. `organizationSlug` is optional; a unique handle is derived
from the name when omitted.

`POST /api/v1/auth/login` -> `200`, body `{ "email", "password", "organizationId"? }`.
Wrong credentials return `401 invalid_credentials`; five consecutive failures lock the account for
15 minutes (`423 account_locked`). `organizationId` selects one of the caller's memberships and
defaults to the first.

`POST /api/v1/auth/refresh` -> `200`, body `{ "refreshToken" }`. Returns a new access and refresh
token. A reused token returns `401 refresh_reused` and revokes the session.

`POST /api/v1/auth/logout` -> `204`, body `{ "refreshToken" }`. Revokes every token in the session.

`GET /api/v1/auth/me` (bearer) -> `200` with `id`, `email`, `displayName`, `organizationId`, `role`,
`sessionId`, `emailVerified`.

`POST /api/v1/auth/change-password` (bearer) -> `204`, body `{ "currentPassword", "newPassword" }`.
Revokes every refresh token belonging to the user.

`POST /api/v1/auth/verify-email/request` (bearer) -> `202`. Issues a single-use 24-hour token and
retires earlier unused ones.

`POST /api/v1/auth/verify-email/confirm` -> `204`, body `{ "token" }`. Expired or reused tokens
return `410 token_expired`; unknown tokens return `400 token_invalid`.

`POST /api/v1/auth/password-reset/request` -> `202`, body `{ "email" }`. Always the same response,
whether or not an account exists. A 1-hour single-use token is issued for an active account.

`POST /api/v1/auth/password-reset/confirm` -> `204`, body `{ "token", "newPassword" }`. Changes the
password, clears lockout, consumes all outstanding reset tokens and revokes every session.

### Session response

```json
{
  "accessToken": "eyJ...",
  "accessTokenExpiresAt": "2026-12-06T07:00:00+00:00",
  "refreshToken": "opaque-value",
  "refreshExpiresAt": "2027-01-05T06:45:00+00:00",
  "user": { "id": "...", "email": "owner@example.test", "displayName": "Owner" },
  "organization": { "id": "...", "name": "Acme", "slug": "acme", "role": "Owner" },
  "role": "Owner"
}
```

## 4. Organisations

`GET /api/v1/organizations` (bearer) -> memberships with `id`, `name`, `slug`, `role`, `joinedAt`.

`POST /api/v1/organizations` (bearer) -> `201` session for a new organisation; the caller becomes
`Owner`. Body `{ "name", "slug"? }`.

`POST /api/v1/auth/switch-organization` (bearer) -> `200` session scoped to the requested
organisation. Body `{ "organizationId" }`; non-members receive `403 not_a_member`.

All routes below require `Owner` or `Administrator` and the tenant must equal the caller's
organisation.

`GET /api/v1/organizations/{organizationId}/members` -> members with `userId`, `email`,
`displayName`, `role`, `joinedAt`.

`POST .../members` -> `201`, body `{ "email", "role" }`. The account must already exist
(`404 user_not_found` otherwise). `409 already_member` for a duplicate.

`PATCH .../members/{userId}` -> `200`, body `{ "role" }`. `409 last_owner` if it would remove the
last owner.

`DELETE .../members/{userId}` -> `204`. `409 last_owner` for the final owner.

`GET .../invitations` -> pending and closed invitations.

`POST .../invitations` -> `201`, body `{ "email", "role", "validityDays"? }`. The response contains
the plaintext `token` exactly once; only its SHA-256 hash is stored. Earlier pending invitations for
the same address are revoked.

`DELETE .../invitations/{invitationId}` -> `204`.

`POST /api/v1/invitations/accept` (bearer) -> `200` member summary, body `{ "token" }`. The signed-in
account's email must match the invitation (`403 invitation_email_mismatch`); expired or used tokens
return `410 invitation_expired`.

## 5. Datasets, imports and dashboards

All routes require a bearer token and resolve the tenant from its `org` claim, then re-check
membership in the database. Roles: `Owner`, `Administrator`, `DataAdministrator`, `Analyst` may
import; every role may read; `Viewer` cannot import.

`POST /api/v1/imports` — `multipart/form-data` with 

| Field / header | Required | Meaning |
| --- | --- | --- |
| `file` | yes | workbook, up to 64 MiB |
| `sheet` | no | worksheet name |
| `datasetId` | no | import a new version into an existing dataset |
| `Idempotency-Key` | no | reuses the completed import for the same organisation |

Returns `201` with `importJobId`, `datasetId`, `datasetVersionId`, `dashboardId`, `versionNumber`
and `reusedExisting`. Invalid workbooks return `422 workbook_invalid`; a foreign dataset returns
`404 dataset_not_found`.

`GET /api/v1/imports?take=20`, `GET /api/v1/imports/{id}` -> import job state.

`GET /api/v1/datasets` -> list; `GET /api/v1/datasets/{id}` -> dataset with version summaries
(version number, sheet, row/column counts, quality score).

`GET /api/v1/dashboards` -> list with `status`, `versionNumber`, `publishedAt`;
`GET /api/v1/dashboards/{id}` -> generated dashboard with ordered sections, widgets, filters and
insights. Every widget carries `values`: the computed KPI, category or monthly points
(`metricKey`, `dimensionValue`, `periodStart`, `value`, `recordCount`) calculated from the analysed
rows when the version was imported.

Dashboard mutations require the `dashboard:manage` policy (`Owner`, `Administrator`,
`DataAdministrator`, `Analyst`, `DashboardEditor`).

`PATCH /api/v1/dashboards/{id}` -> `200`, body `{ "title"?, "subtitle"?, "sections"?: [{ "sectionId",
"title"?, "description"?, "widgets"?: [{ "widgetId", "title"? }] }] }`. Only presentation fields
are accepted; unknown section or widget ids return `404`, blank titles `400`. Each accepted edit
increments `versionNumber` and writes a snapshot.

`POST /api/v1/dashboards/{id}/publish` and `/unpublish` -> `200` dashboard. Publishing sets
`publishedAt` and records a snapshot flagged published; repeating the same transition returns `409`.

`GET /api/v1/dashboards/{id}/revisions` -> version summaries (`versionNumber`, `isPublished`,
`createdByUserId`, `createdAt`).

`GET /api/v1/dashboards/{id}/revisions/{version}` -> the stored JSON snapshot.

`POST /api/v1/dashboards/{id}/revisions/{version}/restore` -> `200` dashboard with a new version
number; the restore itself is recorded as a snapshot.

Another organisation's identifiers return `404`, never `403`, so existence is not disclosed.

## 6. Planned surface (design, not implemented)

MFA: `/auth/mfa`.
Datasets and imports: `/datasets/{id}/profile`, `/quality`, `/imports/{id}/cancel`.
Analytics: `/analytics/query`, `/metrics`, `/semantic-models`.
Dashboard filtering: `/{id}/query` executing widget filters and date ranges.
Reporting: `/reports`, `/{id}/export`, `/schedules`.
Assistant: `/assistant/conversations`, `/{id}/messages`.
Administration: `/admin/jobs`, `/admin/audit`.

All will use cursor or page+size pagination, explicit filter and sort parameters, validation
Problem Details with field errors, and idempotency keys on mutating imports, exports and publishes.
