using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NT.QAMS.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// A register record can point at the record of another module it was raised
    /// against (an instrument, a QC run, a PT plan, a reference standard). The
    /// source is one of several kinds, so it is not a foreign key: the kind's value
    /// domain and the kind/id/label pairing are CHECK constraints, and existence is
    /// checked when the record is created. Adds columns to an RLS table; no rows
    /// are read or written, so no RLS bypass is needed.
    /// </summary>
    public partial class AddRegisterSourceLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "source_id",
                schema: "qams",
                table: "register_record",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_kind",
                schema: "qams",
                table: "register_record",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_ref",
                schema: "qams",
                table: "register_record",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_register_record_tenant_source",
                schema: "qams",
                table: "register_record",
                columns: new[] { "tenant_id", "source_kind", "source_id" });

            // Value domain of RegisterSourceKind.
            migrationBuilder.Sql("""
                ALTER TABLE qams.register_record ADD CONSTRAINT ck_register_record_source_kind_domain
                  CHECK (source_kind IS NULL OR source_kind IN ('Equipment','QcRun','PtPlan','ReferenceStandard')) NOT VALID;
                ALTER TABLE qams.register_record VALIDATE CONSTRAINT ck_register_record_source_kind_domain;
                """);

            // A record has a whole source (kind, id and label) or none.
            migrationBuilder.Sql("""
                ALTER TABLE qams.register_record ADD CONSTRAINT ck_register_record_source_whole
                  CHECK ((source_kind IS NULL AND source_id IS NULL AND source_ref IS NULL)
                      OR (source_kind IS NOT NULL AND source_id IS NOT NULL AND source_ref IS NOT NULL)) NOT VALID;
                ALTER TABLE qams.register_record VALIDATE CONSTRAINT ck_register_record_source_whole;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE qams.register_record DROP CONSTRAINT IF EXISTS ck_register_record_source_whole;
                ALTER TABLE qams.register_record DROP CONSTRAINT IF EXISTS ck_register_record_source_kind_domain;
                """);

            migrationBuilder.DropIndex(
                name: "ix_register_record_tenant_source",
                schema: "qams",
                table: "register_record");

            migrationBuilder.DropColumn(
                name: "source_id",
                schema: "qams",
                table: "register_record");

            migrationBuilder.DropColumn(
                name: "source_kind",
                schema: "qams",
                table: "register_record");

            migrationBuilder.DropColumn(
                name: "source_ref",
                schema: "qams",
                table: "register_record");
        }
    }
}
