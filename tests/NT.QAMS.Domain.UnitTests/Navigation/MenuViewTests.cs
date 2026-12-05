using FluentAssertions;
using NT.QAMS.Domain.Authorization;
using NT.QAMS.Domain.Navigation;
using NT.QAMS.SharedKernel.Primitives;
using Xunit;

namespace NT.QAMS.Domain.UnitTests.Navigation;

/// <summary>
/// The menu-view invariants: a view names only pages the build has, places none
/// twice, and a system view tracks its code definition without inventing version
/// bumps. Plus the catalogue facts the NT Standard view is derived from.
/// </summary>
public class MenuViewTests
{
    private static MenuViewGroup Group(string key, params string[] pages) => new(key, $"nav.{key}", pages);

    [Fact]
    public void The_standard_view_places_every_catalogue_page_exactly_once()
    {
        var view = MenuView.CreateSystem(StandardMenuView.Code, StandardMenuView.Name, StandardMenuView.Groups());

        var placed = view.Groups.SelectMany(g => g.Pages).ToList();
        placed.Should().BeEquivalentTo(PageCatalog.Pages.Select(p => p.Key));
        placed.Should().OnlyHaveUniqueItems();
        view.Groups.Select(g => g.Key).Should().Equal(PageCatalog.StandardGroups.Select(g => g.Key));
        view.IsSystem.Should().BeTrue();
        view.Version.Should().Be(1);
    }

    [Fact]
    public void Catalogue_keys_are_unique_and_every_page_sits_in_a_standard_group()
    {
        PageCatalog.Pages.Select(p => p.Key).Should().OnlyHaveUniqueItems();
        PageCatalog.Pages.Select(p => p.StandardGroup)
            .Should().OnlyContain(g => PageCatalog.StandardGroups.Any(s => s.Key == g));
    }

    [Fact]
    public void Every_required_permission_is_a_key_the_permission_catalogue_knows()
    {
        PageCatalog.Pages
            .Where(p => p.RequiredPermission is not null)
            .Select(p => p.RequiredPermission!)
            .Should().OnlyContain(key => PermissionCatalog.IsKnown(key));
    }

    [Fact]
    public void A_view_cannot_name_a_page_the_application_does_not_have()
    {
        var act = () => MenuView.CreateSystem("x", "X", [Group("a", "dashboard", "no-such-page")]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("MNV-008");
    }

    [Fact]
    public void A_view_cannot_place_a_page_twice_even_across_modules()
    {
        var act = () => MenuView.CreateSystem("x", "X", [Group("a", "dashboard"), Group("b", "tasks", "dashboard")]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("MNV-009");
    }

    [Fact]
    public void A_view_cannot_repeat_a_module_key_or_be_empty()
    {
        var repeated = () => MenuView.CreateSystem("x", "X", [Group("a", "dashboard"), Group("a", "tasks")]);
        var empty = () => MenuView.CreateSystem("x", "X", []);

        repeated.Should().Throw<DomainException>().Which.Code.Should().Be("MNV-007");
        empty.Should().Throw<DomainException>().Which.Code.Should().Be("MNV-005");
    }

    [Fact]
    public void Code_and_name_are_required_and_the_code_is_normalised()
    {
        var noCode = () => MenuView.CreateSystem(" ", "X", [Group("a", "dashboard")]);
        var noName = () => MenuView.CreateSystem("x", " ", [Group("a", "dashboard")]);

        noCode.Should().Throw<DomainException>().Which.Code.Should().Be("MNV-001");
        noName.Should().Throw<DomainException>().Which.Code.Should().Be("MNV-003");
        MenuView.CreateSystem("  NT-Standard ", " NT Standard ", [Group("a", "dashboard")])
            .Code.Should().Be("nt-standard");
    }

    [Fact]
    public void Synchronising_an_unchanged_definition_changes_nothing()
    {
        var view = MenuView.CreateSystem(StandardMenuView.Code, StandardMenuView.Name, StandardMenuView.Groups());

        view.SynchronizeWith(StandardMenuView.Name, StandardMenuView.Groups()).Should().BeFalse();
        view.Version.Should().Be(1);
    }

    [Fact]
    public void Synchronising_a_changed_definition_replaces_it_and_bumps_the_version()
    {
        var view = MenuView.CreateSystem("x", "X", [Group("a", "dashboard", "tasks")]);

        var changed = view.SynchronizeWith("X", [Group("a", "tasks", "dashboard")]);

        changed.Should().BeTrue();
        view.Version.Should().Be(2);
        view.Groups.Single().Pages.Should().Equal("tasks", "dashboard");
    }
}
