using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NT.QAMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClientMenuCustomization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "base_view_version",
                schema: "saas",
                table: "tenant_navigation",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "change_reason",
                schema: "saas",
                table: "tenant_navigation",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "overrides",
                schema: "saas",
                table: "tenant_navigation",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "revision",
                schema: "saas",
                table: "tenant_navigation",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "base_view_version",
                schema: "saas",
                table: "tenant_navigation");

            migrationBuilder.DropColumn(
                name: "change_reason",
                schema: "saas",
                table: "tenant_navigation");

            migrationBuilder.DropColumn(
                name: "overrides",
                schema: "saas",
                table: "tenant_navigation");

            migrationBuilder.DropColumn(
                name: "revision",
                schema: "saas",
                table: "tenant_navigation");
        }
    }
}
