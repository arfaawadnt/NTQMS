using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NT.QAMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRegisterEvidenceAndNcLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // register_record and nonconformance are FORCE-RLS tables: without the
            // bypass the referential-integrity check of the new FK cannot see them.
            migrationBuilder.Sql("SET LOCAL app.bypass_rls = 'on';");

            migrationBuilder.AddColumn<Guid>(
                name: "linked_nc_id",
                schema: "qams",
                table: "register_record",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "linked_nc_ref",
                schema: "qams",
                table: "register_record",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "register_evidence",
                schema: "qams",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    added_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    added_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    register_record_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_register_evidence", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_register_evidence_record",
                        columns: x => new { x.tenant_id, x.register_record_id },
                        principalSchema: "qams",
                        principalTable: "register_record",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_register_record_tenant_id_linked_nc_id",
                schema: "qams",
                table: "register_record",
                columns: new[] { "tenant_id", "linked_nc_id" });

            migrationBuilder.CreateIndex(
                name: "ux_register_evidence_tenant_record_file",
                schema: "qams",
                table: "register_evidence",
                columns: new[] { "tenant_id", "register_record_id", "file_id" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_register_record_linked_nonconformance",
                schema: "qams",
                table: "register_record",
                columns: new[] { "tenant_id", "linked_nc_id" },
                principalSchema: "qams",
                principalTable: "nonconformance",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            // Mandatory FORCE RLS + tenant_isolation policy on the new tenant table.
            migrationBuilder.Sql("""
                ALTER TABLE qams.register_evidence ENABLE ROW LEVEL SECURITY;
                ALTER TABLE qams.register_evidence FORCE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS tenant_isolation ON qams.register_evidence;
                CREATE POLICY tenant_isolation ON qams.register_evidence
                  FOR ALL
                  USING (tenant_id = NULLIF(current_setting('app.current_tenant', true), '')::uuid
                         OR current_setting('app.bypass_rls', true) = 'on')
                  WITH CHECK (tenant_id = NULLIF(current_setting('app.current_tenant', true), '')::uuid
                         OR current_setting('app.bypass_rls', true) = 'on');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("SET LOCAL app.bypass_rls = 'on';");

            migrationBuilder.DropForeignKey(
                name: "fk_register_record_linked_nonconformance",
                schema: "qams",
                table: "register_record");

            migrationBuilder.DropTable(
                name: "register_evidence",
                schema: "qams");

            migrationBuilder.DropIndex(
                name: "ix_register_record_tenant_id_linked_nc_id",
                schema: "qams",
                table: "register_record");

            migrationBuilder.DropColumn(
                name: "linked_nc_id",
                schema: "qams",
                table: "register_record");

            migrationBuilder.DropColumn(
                name: "linked_nc_ref",
                schema: "qams",
                table: "register_record");
        }
    }
}
