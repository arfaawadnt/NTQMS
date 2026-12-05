using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NT.QAMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRegisterEngine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "register_definition",
                schema: "saas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    definition = table.Column<string>(type: "jsonb", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "text", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_register_definition", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "register_record",
                schema: "qams",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    definition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    register_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    record_ref = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    field_values = table.Column<string>(type: "jsonb", nullable: false),
                    stage_key = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    due_date = table.Column<DateOnly>(type: "date", nullable: true),
                    void_reason = table.Column<string>(type: "text", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "text", nullable: true),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_register_record", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_register_record_register_definition_definition_id",
                        column: x => x.definition_id,
                        principalSchema: "saas",
                        principalTable: "register_definition",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "register_stage_change",
                schema: "qams",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_stage = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    to_stage = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    comment = table.Column<string>(type: "text", nullable: true),
                    register_record_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_register_stage_change", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_register_stage_change_record",
                        columns: x => new { x.tenant_id, x.register_record_id },
                        principalSchema: "qams",
                        principalTable: "register_record",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_register_definition_code_version",
                schema: "saas",
                table: "register_definition",
                columns: new[] { "code", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_register_record_definition_id",
                schema: "qams",
                table: "register_record",
                column: "definition_id");

            migrationBuilder.CreateIndex(
                name: "ix_register_record_tenant_id_register_code_status",
                schema: "qams",
                table: "register_record",
                columns: new[] { "tenant_id", "register_code", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_register_record_tenant_id_record_ref",
                schema: "qams",
                table: "register_record",
                columns: new[] { "tenant_id", "record_ref" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_register_stage_change_tenant_id_register_record_id",
                schema: "qams",
                table: "register_stage_change",
                columns: new[] { "tenant_id", "register_record_id" });

            // Mandatory FORCE RLS + tenant_isolation policy on every tenant table.
            // saas.register_definition is control-plane data with no tenant column.
            foreach (var t in new[] { "register_record", "register_stage_change" })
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

            // Value domain of RegisterRecordStatus (Open, Closed, Voided).
            migrationBuilder.Sql("""
                ALTER TABLE qams.register_record ADD CONSTRAINT ck_register_record_status_domain
                  CHECK (status IN ('Open','Closed','Voided')) NOT VALID;
                ALTER TABLE qams.register_record VALIDATE CONSTRAINT ck_register_record_status_domain;
                """);

            // A closed record is final: the database itself rejects UPDATE/DELETE once
            // status is Closed. The update INTO Closed is allowed, because the OLD row
            // is not yet frozen when it happens. Stage history is only ever inserted.
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS frozen_immutability ON qams.register_record;
                CREATE TRIGGER frozen_immutability
                    BEFORE UPDATE OR DELETE ON qams.register_record
                    FOR EACH ROW EXECUTE FUNCTION qams.reject_frozen_mutation('status', 'Closed');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS frozen_immutability ON qams.register_record;");

            migrationBuilder.DropTable(
                name: "register_stage_change",
                schema: "qams");

            migrationBuilder.DropTable(
                name: "register_record",
                schema: "qams");

            migrationBuilder.DropTable(
                name: "register_definition",
                schema: "saas");
        }
    }
}
