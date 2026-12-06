using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExChart.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AccountLifecycleAndDashboardStudio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "email_verified_at",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "published_at",
                table: "dashboards",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "published_by_user_id",
                table: "dashboards",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "dashboards",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "updated_by_user_id",
                table: "dashboards",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "version_number",
                table: "dashboards",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "dashboard_revisions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    dashboard_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    snapshot = table.Column<string>(type: "jsonb", nullable: false),
                    is_published = table.Column<bool>(type: "boolean", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_dashboard_revisions", x => x.id);
                    table.ForeignKey(
                        name: "fk_dashboard_revisions_dashboards_dashboard_id",
                        column: x => x.dashboard_id,
                        principalTable: "dashboards",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "dashboard_widget_values",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                    widget_id = table.Column<Guid>(type: "uuid", nullable: false),
                    metric_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    dimension_value = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    period_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    value = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    record_count = table.Column<long>(type: "bigint", nullable: false),
                    ordinal = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_dashboard_widget_values", x => x.id);
                    table.ForeignKey(
                        name: "fk_dashboard_widget_values_dashboard_widgets_widget_id",
                        column: x => x.widget_id,
                        principalTable: "dashboard_widgets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "identity_tokens",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    purpose = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_identity_tokens", x => x.id);
                    table.ForeignKey(
                        name: "fk_identity_tokens_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_dashboard_revisions_dashboard_id_version_number",
                table: "dashboard_revisions",
                columns: new[] { "dashboard_id", "version_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_dashboard_revisions_organization_id",
                table: "dashboard_revisions",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "ix_dashboard_widget_values_organization_id",
                table: "dashboard_widget_values",
                column: "organization_id");

            migrationBuilder.CreateIndex(
                name: "ix_dashboard_widget_values_widget_id_ordinal",
                table: "dashboard_widget_values",
                columns: new[] { "widget_id", "ordinal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_identity_tokens_token_hash",
                table: "identity_tokens",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_identity_tokens_user_id_purpose",
                table: "identity_tokens",
                columns: new[] { "user_id", "purpose" });

            EnableTenantRowLevelSecurity(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            DisableTenantRowLevelSecurity(migrationBuilder);

            migrationBuilder.DropTable(
                name: "dashboard_revisions");

            migrationBuilder.DropTable(
                name: "dashboard_widget_values");

            migrationBuilder.DropTable(
                name: "identity_tokens");

            migrationBuilder.DropColumn(
                name: "email_verified_at",
                table: "users");

            migrationBuilder.DropColumn(
                name: "published_at",
                table: "dashboards");

            migrationBuilder.DropColumn(
                name: "published_by_user_id",
                table: "dashboards");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "dashboards");

            migrationBuilder.DropColumn(
                name: "updated_by_user_id",
                table: "dashboards");

            migrationBuilder.DropColumn(
                name: "version_number",
                table: "dashboards");
        }

        /// <summary>
        /// Every table that carries an organisation id is protected by a policy reading the session
        /// setting published by <c>TenantCommandInterceptor</c>. Identity and organisation bootstrap
        /// tables are deliberately excluded: sign-in must read memberships before a tenant exists.
        /// Policies take effect for the application's database role, which must not own the tables and
        /// must not be a superuser; see docs/SECURITY.md.
        /// </summary>
        private static readonly string[] TenantTables =
        [
            "organization_invitations",
            "datasets",
            "dataset_versions",
            "dataset_columns",
            "column_top_values",
            "quality_issues",
            "metrics",
            "dimensions",
            "dashboards",
            "dashboard_sections",
            "dashboard_widgets",
            "widget_metrics",
            "dashboard_filters",
            "dashboard_insights",
            "dashboard_revisions",
            "dashboard_widget_values",
            "import_jobs",
        ];

        private static void EnableTenantRowLevelSecurity(MigrationBuilder migrationBuilder)
        {
            foreach (var table in TenantTables)
            {
                migrationBuilder.Sql($"""
                    ALTER TABLE "{table}" ENABLE ROW LEVEL SECURITY;
                    ALTER TABLE "{table}" FORCE ROW LEVEL SECURITY;
                    CREATE POLICY "tenant_isolation" ON "{table}"
                        USING ("organization_id" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
                        WITH CHECK ("organization_id" = NULLIF(current_setting('app.organization_id', true), '')::uuid);
                    """);
            }
        }

        private static void DisableTenantRowLevelSecurity(MigrationBuilder migrationBuilder)
        {
            foreach (var table in TenantTables)
            {
                migrationBuilder.Sql($"""
                    DROP POLICY IF EXISTS "tenant_isolation" ON "{table}";
                    ALTER TABLE IF EXISTS "{table}" DISABLE ROW LEVEL SECURITY;
                    """);
            }
        }
    }
}
