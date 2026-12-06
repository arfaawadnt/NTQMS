using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NT.QAMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddObservationAudits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "observation_audit",
                schema: "qams",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: true),
                    department_id = table.Column<Guid>(type: "uuid", nullable: true),
                    audit_ref = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    tool_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    unit = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    observed_on = table.Column<DateOnly>(type: "date", nullable: false),
                    observer_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    notes = table.Column<string>(type: "text", nullable: true),
                    opportunities = table.Column<int>(type: "integer", nullable: false),
                    compliant = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    void_reason = table.Column<string>(type: "text", nullable: true),
                    voided_by = table.Column<Guid>(type: "uuid", nullable: true),
                    voided_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "text", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_observation_audit", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "observation_line",
                schema: "qams",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criterion_key = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    opportunities = table.Column<int>(type: "integer", nullable: false),
                    compliant = table.Column<int>(type: "integer", nullable: false),
                    observation_audit_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_observation_line", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_observation_line_audit",
                        columns: x => new { x.tenant_id, x.observation_audit_id },
                        principalSchema: "qams",
                        principalTable: "observation_audit",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_observation_audit_tenant_id_tool_code_observed_on",
                schema: "qams",
                table: "observation_audit",
                columns: new[] { "tenant_id", "tool_code", "observed_on" });

            migrationBuilder.CreateIndex(
                name: "ux_observation_audit_tenant_id_audit_ref",
                schema: "qams",
                table: "observation_audit",
                columns: new[] { "tenant_id", "audit_ref" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_observation_line_tenant_audit_criterion",
                schema: "qams",
                table: "observation_line",
                columns: new[] { "tenant_id", "observation_audit_id", "criterion_key" },
                unique: true);

            // Mandatory FORCE RLS + tenant_isolation policy on every tenant table.
            foreach (var t in new[] { "observation_audit", "observation_line" })
            {
                migrationBuilder.Sql($"""
                    ALTER TABLE qams.{t} ENABLE ROW LEVEL SECURITY;
                    ALTER TABLE qams.{t} FORCE ROW LEVEL SECURITY;
                    DROP POLICY IF EXISTS tenant_isolation ON qams.{t};
                    CREATE POLICY tenant_isolation ON qams.{t}
                      FOR ALL
                      USING (tenant_id = NULLIF(current_setting('app.current_tenant', true), '')::uuid
                             OR current_setting('app.bypass_rls', true) = 'on')
                      WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant', true), '')::uuid
                             OR current_setting('app.bypass_rls', true) = 'on');
                    """);
            }

            // Value domain of ObservationAuditStatus, and the counting rule the compliance
            // figures rest on: something was observed, and compliant never exceeds it.
            migrationBuilder.Sql("""
                ALTER TABLE qams.observation_audit ADD CONSTRAINT ck_observation_audit_status_domain
                  CHECK (status IN ('Recorded','Voided')) NOT VALID;
                ALTER TABLE qams.observation_audit VALIDATE CONSTRAINT ck_observation_audit_status_domain;
                ALTER TABLE qams.observation_audit ADD CONSTRAINT ck_observation_audit_counts
                  CHECK (opportunities > 0 AND compliant BETWEEN 0 AND opportunities) NOT VALID;
                ALTER TABLE qams.observation_audit VALIDATE CONSTRAINT ck_observation_audit_counts;
                ALTER TABLE qams.observation_line ADD CONSTRAINT ck_observation_line_counts
                  CHECK (opportunities > 0 AND compliant BETWEEN 0 AND opportunities) NOT VALID;
                ALTER TABLE qams.observation_line VALIDATE CONSTRAINT ck_observation_line_counts;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "observation_line",
                schema: "qams");

            migrationBuilder.DropTable(
                name: "observation_audit",
                schema: "qams");
        }
    }
}
