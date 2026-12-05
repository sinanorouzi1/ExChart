# ER diagram (target model)

Status: design only; no tables exist yet. Core relationships, omitting audit columns.

```
users 1---* user_sessions
  | 1---* external_logins
  | 1---* mfa_credentials
  | *---* roles (through user_roles, scoped to organization)

organizations 1---* organization_members *---1 users
  | 1---* organization_invitations
  | 1---1 organization_settings
  | 1---* licenses 1---* license_entitlements
  |             | 1---* license_activations
  |             | 1---* license_audit_events
  |
  | 1---* datasets 1---* dataset_versions 1---* dataset_columns
  |            |            | 1---* worksheets
  |            |            | 1---1 data_profiles
  |            |            | 1---1 data_quality_results
  |            |            | 1---* data_relationships
  |            | 1---* dataset_files *---1 storage_objects
  |            | 1---* import_jobs 1---* import_errors
  |            |
  |            | 1---1 semantic_models 1---* metrics 1---* metric_dependencies
  |                             | 1---* dimensions
  |                             | 1---* analytical_queries
  |                             | 1---* saved_analyses *
  |
  | 1---* dashboards 1---* dashboard_versions 1---* dashboard_widgets
  |                  |                    | 1---* dashboard_layouts
  |                  |                    | 1---* dashboard_filters
  |                  | 1---* dashboard_permissions
  |                  | 1---* comments
  |                  | 1---* annotations
  |
  | 1---* ai_providers 1---1 ai_configurations
  | 1---* conversations 1---* messages
  | 1---* ai_usage_records
  |
  | 1---* reports 1---* report_executions
  |          | 1---1 report_templates
  |          | 1---* scheduled_reports
  |
  | 1---* activity_events
  | 1---* audit_logs
  | 1---* notifications

storage_references: storage_object_id -> (owner_type, owner_id)
```

## Ownership rules

- `dashboard_versions` are immutable snapshots; publishing moves a pointer, never edits a version.
- `analytical_queries` store the allowlisted operation and parameters used for a result, so any
  number shown to a user can be reproduced.
- `ai_usage_records` reference the analytical operations the assistant invoked, so an explanation
  can be traced back to computed values.
- `comments` and `annotations` point at a dashboard or widget id; deleting a widget keeps the
  comment anchored to the dashboard version for history.

## Tenancy

Every box under `organizations` carries `organization_id`. Cross-tenant foreign keys are
impossible by construction because child rows validate against the same organisation in the
repository layer, and RLS blocks any missed filter. `storage_references` are resolved only through
an owner already scoped to the tenant.
