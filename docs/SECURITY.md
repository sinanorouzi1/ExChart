# Security

## Current posture (important)

The API now has password authentication, JWT access tokens, rotating refresh tokens and
organisation-scoped authorisation. It still lacks email verification, password reset, MFA, rate
limiting and Row-Level Security, so it must not be exposed beyond localhost. This document
separates what exists from what is mandatory before any deployment.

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

- **Password storage.** PBKDF2-SHA256 with 210,000 iterations, a 16-byte random salt per password
  and a versioned, self-describing hash format. Verification is constant-time. Unknown accounts are
  verified against a dummy hash so response timing does not reveal existence.
- **Account lockout.** Five consecutive failures lock the account for 15 minutes; successful login
  resets the counter.
- **Tokens.** 15-minute HMAC-SHA256 access tokens carrying user, organisation, role and session;
  30-day opaque refresh tokens stored only as SHA-256 hashes; rotation on every refresh and
  whole-session revocation when a rotated token is replayed. Logout revokes the session.
- **Tenant scoping.** Every tenant-owned row carries `organization_id`; EF global query filters are
  parameterised per context; repositories reject writes for a different organisation; an unresolved
  tenant matches no rows. The tenant is read from the validated token's `org` claim and membership is
  re-checked in the database on every authenticated request, so a removed member or forged claim is
  rejected. `tests/ExChart.Persistence.Tests` and `tests/ExChart.Api.Tests` prove read, write,
  dashboard, import-job, HTTP and unresolved-tenant isolation against a real database. Row-Level
  Security is not yet enabled.
- **Authorisation.** Read and import policies are evaluated from the token role claim; tests assert
  that anonymous callers get 401 and viewers cannot import (403). There is no endpoint that accepts
  an organisation id from the request body.

## Required before the first deployment (blocking)

1. **Account lifecycle**: email verification, password reset, MFA, member invitations and role
   management, and revocation of all sessions when a password changes.
2. **Rate limiting** per identity and per IP on login, refresh and upload endpoints (lockout covers
   only per-account password guessing).
3. **Database-level isolation**: Row-Level Security on every tenant table with a per-transaction
   connection interceptor and direct-SQL tests. Application filters are in place but are the only
   enforcement today.
4. **Authorization completeness**: member-management endpoints with a last-owner invariant; every
   new endpoint must declare a policy and have a denial test.
5. **CSRF and cookies**: if cookies are introduced for the web app, SameSite, CSRF tokens,
   `Secure`/`HttpOnly`/`__Host-` prefixes and a strict CORS allowlist.
6. **Secrets**: the signing key comes from the platform secret store, is at least 32 characters and
   is rotated with an overlap window; no secrets in source or images.
7. **Audit logging** for authentication events, permission changes, imports, exports and licence
   activation, with actor, tenant, target and timestamp.
8. **Antivirus scanning** of uploads before parsing, or an explicit documented acceptance decision.
9. **TLS** termination, HSTS, secure headers, and encrypted backups.
10. **Data lifecycle**: retention settings, deletion propagation to blobs, export endpoints that
    respect permissions.
11. **Refresh-token hygiene**: scheduled deletion of expired tokens and a maximum active sessions
    policy.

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
