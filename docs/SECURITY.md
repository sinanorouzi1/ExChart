# Security

## Current posture (important)

The API has **no authentication or authorization**. It must not be exposed beyond localhost.
Persistence exists, so tenant data can now be stored — but the tenant can only be established
programmatically, not from a signed-in principal. This document separates what exists from what is
mandatory before any deployment.

## Implemented now

- **Untrusted upload handling.** Only cell values are read; macros are never executed and formulas
  are never evaluated. File format is validated against its signature before parsing. Upload size
  is capped at 64 MiB by request body limit and form limit, and rows at 250,000.
- **No silent repair.** Malformed CSV quoting is an error, not an inferred fix.
- **Bounded failure messages.** Parser errors return a concise message; unexpected exceptions are
  rendered by the built-in Problem Details handler without stack traces.
- **No secrets in the repository.** `.gitignore` excludes `.env`, key material and licence files.
- **Deterministic strictness.** Nullable reference types, warnings-as-errors and reference
  assemblies keep the compile surface honest.

- **Tenant scoping.** Every tenant-owned row carries `organization_id`; EF global query filters are
  parameterised per context; repositories reject writes for a different organisation; an unresolved
  tenant matches no rows. `tests/ExChart.Persistence.Tests` proves read, write, dashboard, import-job
  and unresolved-tenant isolation against a real PostgreSQL database. Row-Level Security is not yet
  enabled.

## Required before the first deployment (blocking)

1. **Authentication**: password hashing with a memory-hard algorithm (Argon2id or PBKDF2 with
   current guidance), email verification, refresh-token rotation with reuse detection, session
   revocation, MFA, account lockout.
2. **Authorization**: central permission policies, resource-level checks, no reliance on hidden UI.
   Every endpoint declares a permission; tests assert denial without it.
3. **Tenant isolation**: organisation resolved from the validated principal, not the request. Query
   filters, scoped repositories and cross-tenant tests are implemented; Row-Level Security and
   principal-based resolution remain required.
4. **CSRF and cookies**: SameSite cookies, CSRF tokens for cookie-authenticated mutations,
   `Secure`/`HttpOnly`/`__Host-` prefixes, strict CORS allowlists.
5. **Secrets**: no secrets in source; per-environment secret store; encryption keys rotatable.
6. **Rate limiting** per identity and per IP on auth and upload endpoints.
7. **Audit logging** for authentication events, permission changes, exports, sharing and licence
   activation, with actor, tenant, target and timestamp.
8. **Antivirus scanning** of uploads before parsing, or an explicit documented acceptance decision.
9. **TLS** termination, HSTS, secure headers, and encrypted backups.
10. **Data lifecycle**: retention settings, deletion propagation to blobs, export endpoints that
    respect permissions.

## Threat model highlights (import path)

| Threat | Control |
| --- | --- |
| Zip bomb / decompression bomb | size limits before parse, row cap, worker timeouts, memory ceilings |
| Macro or formula execution | values only; no evaluation engine is invoked |
| CSV formula injection on export | prefix untrusted cells starting with `= + - @` on export (pending export milestone) |
| Path traversal via file name | generated storage keys; original name is metadata only |
| XXE / external entity in XLSX | readers do not resolve external entities; no DTD processing |
| Resource exhaustion | request limits, row cap, per-job concurrency limits, per-tenant quotas |
| Ambiguous data misinterpreted | strict inference, quality warnings, no silent coercion |
| Prompt injection via data (AI milestone) | data is never treated as instructions; assistant uses allowlisted operations only |

## Licensing and key material

Licence verification uses an embedded **public** key only. The vendor private signing key must never
enter this repository, build output, container image or client. See `LICENSING.md`.

## Privacy

Design follows GDPR principles: data minimisation, purpose limitation, deletion and export. AI
requests may only include the aggregates needed to answer a question, never whole datasets, and
never data outside the requesting user's authorisation. Telemetry is optional and off by default
for self-hosted installs; no hidden collection.

## Claims

This project does not hold ISO 27001, SOC 2 or any other certification. Marketing must not imply
otherwise until the relevant audits are completed.
