# Strategic review: is the accumulated complexity worth it?

Last updated: 2026-12-07. Companion to `docs/STATUS.md` and `docs/ROADMAP_AND_STATUS.md`.

## Short answer

Yes for the analytical core and tenant isolation; partially for the dashboard studio and
account lifecycle; no for several deferred items until a real customer asks. The complexity
that exists is load-bearing, not decorative, but a few pieces were built ahead of need and
should be deferred or simplified.

## What is load-bearing (keep)

- **Analytical core (ingestion → profiling → semantics → aggregation → planning → insights).**
  This is the product. Strict parsing, recorded omissions, computed values and the
  "numbers must trace to an aggregate" rule are the whole point; no simplification is safe.
- **Tenant isolation (EF filters + per-request membership check + RLS on 17 tables).**
  Non-negotiable for an enterprise product. The cost is real (interceptors, migrations,
  non-superuser role, tests) but a data leak is fatal. Keep.
- **Immutable dataset versions and computed widget values.** Dashboards that drift from
  their data are worse than no dashboards. Keep the "compute once, store, filter
  declaratively" model.
- **Hashed, single-use, expiring tokens for verification and reset; reuse detection on
  refresh tokens; lockout.** These are table stakes for account security. Keep.

## What is ahead of need (defer or simplify)

- **Dashboard editing/versioning/restore** is a large surface (snapshots, revisions,
  restore, publish/unpublish) built before a customer has asked to edit a dashboard.
  Keep publish/unpublish and immutable versions; defer restore and per-widget layout
  control until a real editing workflow exists. The current editor only renames sections,
  which proves the versioning machinery but delivers little.
- **Member administration, invitations, password change** are correct but were delivered
  as a block. Fine to keep; do not extend (no roles UI beyond the six already defined)
  until asked.
- **RLS on identity tables (`users`, `organizations`, `organization_members`,
  `refresh_tokens`)** is documented as a gap. Do not chase it: sign-in must read
  memberships before a tenant exists, and a user-scoped policy adds a second session
  variable and a second failure mode. Revisit only if a compliance review demands it.
- **MFA, audit log, CAPTCHA** are not started. They are the right next identity work,
  but ship audit log first (cheap, high value) and MFA second; CAPTCHA only if abuse
  appears.
- **Background import worker + object storage** is the correct answer for large files,
  but the synchronous path with a 250,000-row guard is honest and testable today. Build
  the worker when a customer hits the guard, not before.
- **DuckDB/Parquet analytical store** is the right long-term home for facts, but the
  in-memory engine keeps the product honest about limits. Defer until interactive
  filters are actually required.
- **AI assistant, licensing, collaboration, admin console, reporting/export** are
  not started and should stay not started until the core loop (import → dashboard →
  publish) is used by a real user.

## Complexity that should be removed now

- **Tokens in `localStorage`** in the web app is a documented production gap, not a
  feature. It should be replaced with httpOnly cookies before any public deployment,
  but that is a web-app-only change and does not need backend work.
- **The temporary Cloudflare tunnel** is operational scaffolding, not product. It should
  not be committed as a dependency; `run-live.sh` is acceptable as a dev helper only.

## Recommended posture

1. Stop expanding the dashboard studio; keep it at "rename sections + publish".
2. Ship audit logging and a real email provider next (identity hardening, cheap wins).
3. Do not start MFA, the worker, DuckDB, AI, licensing or collaboration until a user
   or a deployment demands them.
4. Keep the analytical core and tenant isolation as the non-negotiable centre of the
   product; everything else is optional.

## Bottom line

The repository is a credible, well-tested analytical core with honest limits. The risk is
not that it is too complex; it is that the next delivery tries to close every gap at
once. Pick one gap, close it with tests, ship it, and document the rest as deferred.
