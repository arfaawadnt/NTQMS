using System.Linq;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NT.QAMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GrantObservationAuditPermissions : Migration
    {
        // The observation-audit permissions are new, and role seeding is additive per
        // role name: the roles a client already has do not gain new keys on upgrade.
        // This one-time grant gives each client's built-in roles what SystemRoleCatalog
        // gives the same roles of a newly provisioned client. It runs once: a key an
        // administrator later takes away stays away. Roles a client created itself are
        // left alone — their administrator decides.
        private static readonly (string RoleName, string[] Keys)[] Grants =
        [
            ("TENANT ADMINISTRATOR", ["observation-audits.view", "observation-audits.create", "observation-audits.void"]),
            ("QUALITY MANAGER", ["observation-audits.view", "observation-audits.create", "observation-audits.void"]),
            ("DEPARTMENT HEAD", ["observation-audits.view", "observation-audits.create"]),
            ("ANALYST", ["observation-audits.view", "observation-audits.create"]),
            ("EXTERNAL AUDITOR", ["observation-audits.view"]),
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
            // Reverting past this point removes the module's keys from the built-in
            // roles; the previous build does not know them.
            migrationBuilder.Sql("SET LOCAL app.bypass_rls = 'on';");
            migrationBuilder.Sql("""
                DELETE FROM qams.role_permission p
                USING qams.role r
                WHERE r.tenant_id = p.tenant_id AND r.id = p.role_id AND r.is_system
                  AND p.permission_key LIKE 'observation-audits.%';
                """);
        }
    }
}
