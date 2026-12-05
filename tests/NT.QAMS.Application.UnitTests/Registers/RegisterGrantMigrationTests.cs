using System.Reflection;
using FluentAssertions;
using NT.QAMS.Application.Authorization;
using NT.QAMS.Infrastructure.Persistence.Migrations;
using Xunit;

namespace NT.QAMS.Application.UnitTests.Registers;

/// <summary>
/// The one-time migration that grants the register permissions to the built-in
/// roles of existing clients repeats, in SQL, what <see cref="SystemRoleCatalog"/>
/// gives the same roles of a new client. If the two disagreed, an upgraded client
/// and a new client would behave differently for the same role.
/// </summary>
public class RegisterGrantMigrationTests
{
    private static bool IsRegisterKey(string key) =>
        key.StartsWith("registers.", StringComparison.Ordinal) || key.StartsWith("confidential-registers.", StringComparison.Ordinal);

    [Fact]
    public void The_upgrade_grant_matches_what_a_new_client_is_seeded_with()
    {
        var field = typeof(GrantRegisterPermissions).GetField("Grants", BindingFlags.NonPublic | BindingFlags.Static)!;
        var migrated = ((ValueTuple<string, string[]>[])field.GetValue(null)!)
            .ToDictionary(g => g.Item1, g => g.Item2.OrderBy(k => k, StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);

        var definitions = typeof(SystemRoleCatalog).GetMethod("Definitions", BindingFlags.NonPublic | BindingFlags.Static)!;
        var seeded = ((IEnumerable<(string Name, string Description, IReadOnlyList<string> Keys)>)definitions.Invoke(null, null)!)
            .ToDictionary(
                d => d.Name.ToUpperInvariant(),
                d => d.Keys.Where(IsRegisterKey).OrderBy(k => k, StringComparer.Ordinal).ToArray(),
                StringComparer.Ordinal);

        migrated.Keys.Should().BeEquivalentTo(seeded.Keys);
        foreach (var (role, keys) in seeded)
        {
            migrated[role].Should().Equal(keys, "role {0}", role);
        }
    }
}
