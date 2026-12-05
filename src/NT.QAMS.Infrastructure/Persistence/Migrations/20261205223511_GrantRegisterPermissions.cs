using System.Linq;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NT.QAMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GrantRegisterPermissions : Migration
    {
        /// <inheritdoc />
        // The register permissions are new, and role seeding is additive per role
        // name: the roles a client already has do not gain new keys on upgrade. This
        // one-time grant gives each client's built-in roles what SystemRoleCatalog
        // gives the same roles of a newly provisioned client, so the registers are
        // usable on first sign-in after the upgrade. It runs once: a key an
        // administrator later takes away stays away. Roles a client created itself
        // are left alone — their administrator decides.
        private static readonly (string RoleName, string[] Keys)[] Grants =
        [
            ("TENANT ADMINISTRATOR",
            [
                "registers.view", "registers.create", "registers.edit", "registers.approve", "registers.void",
                "registers.export", "confidential-registers.view",
            ]),
            ("QUALITY MANAGER",
            [
                "registers.view", "registers.create", "registers.edit", "registers.approve", "registers.void",
                "registers.export", "confidential-registers.view",
            ]),
            ("DEPARTMENT HEAD", ["registers.view", "registers.create", "registers.edit", "registers.export"]),
            ("ANALYST", ["registers.view", "registers.create", "registers.edit"]),
            ("EXTERNAL AUDITOR", ["registers.view", "registers.export"]),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // role and role_permission are FORCE-RLS tables; the migration has no tenant.
            migrationBuilder.Sql("SET LOCAL app.bypass_rls = 'on';");

            foreach (var (roleName, keys) in Grants)
            {
                var values = string.Join(", ", keys.Select(k => $"('{k}')"));
                migrationBuilder.Sql($"""
                    INSERT INTO qams.role_permission (tenant_id, role_id, permission_key)
                    SELECT r.tenant_id, r.id, k.permission_key
                    FROM qams.role r
                    CROSS JOIN (VALUES {values}) AS k(permission_key)
                    WHERE r.is_system AND r.normalized_name = '{roleName}'
                    ON CONFLICT DO NOTHING;
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Reverting past this point removes the register module's keys from the
            // built-in roles; the previous build does not know them.
            migrationBuilder.Sql("SET LOCAL app.bypass_rls = 'on';");
            migrationBuilder.Sql("""
                DELETE FROM qams.role_permission p
                USING qams.role r
                WHERE r.tenant_id = p.tenant_id AND r.id = p.role_id AND r.is_system
                  AND (p.permission_key LIKE 'registers.%' OR p.permission_key = 'confidential-registers.view');
                """);
        }
    }
}
