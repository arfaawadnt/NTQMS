using FluentAssertions;
using NT.QAMS.Domain.Navigation;
using NT.QAMS.SharedKernel.Primitives;
using Xunit;

namespace NT.QAMS.Domain.UnitTests.Navigation;

/// <summary>
/// The shipped views are valid arrangements that account for every page, and a
/// client's assignment only records a change when there is one.
/// </summary>
public class SystemMenuViewCatalogTests
{
    public static TheoryData<string> Codes() => new(SystemMenuViewCatalog.All.Select(v => v.Code));

    private static SystemMenuViewDefinition Definition(string code) =>
        SystemMenuViewCatalog.All.Single(v => v.Code == code);

    private static MenuView View(string code)
    {
        var definition = Definition(code);
        return MenuView.CreateSystem(definition.Code, definition.Name, definition.Groups);
    }

    [Fact]
    public void The_platform_ships_the_standard_view_and_one_per_accreditation_vision()
    {
        SystemMenuViewCatalog.All.Select(v => v.Code).Should().Equal(
            StandardMenuView.Code, SystemMenuViewCatalog.Gahar, SystemMenuViewCatalog.Who, SystemMenuViewCatalog.Iso);
    }

    [Theory]
    [MemberData(nameof(Codes))]
    public void Every_shipped_view_is_a_valid_arrangement(string code)
    {
        var act = () => View(code);

        act.Should().NotThrow();
    }

    [Theory]
    [MemberData(nameof(Codes))]
    public void Every_catalogue_page_is_either_placed_or_knowingly_hidden(string code)
    {
        var definition = Definition(code);
        var placed = definition.Groups.SelectMany(g => g.Pages).ToList();

        placed.Should().NotIntersectWith(definition.Hidden);
        placed.Concat(definition.Hidden).Should().BeEquivalentTo(PageCatalog.Pages.Select(p => p.Key));
    }

    [Theory]
    [MemberData(nameof(Codes))]
    public void No_view_hides_the_pages_a_client_administers_itself_with(string code)
    {
        Definition(code).Hidden.Should().NotContain(["users", "roles", "security-settings"]);
    }

    [Fact]
    public void The_who_view_follows_the_twelve_quality_system_essentials_in_order()
    {
        var modules = Definition(SystemMenuViewCatalog.Who).Groups.Select(g => g.Key).ToList();

        modules.Should().Equal(
            [PageCatalog.GroupOverview, .. Enumerable.Range(1, 12).Select(n => $"qse{n}"), PageCatalog.GroupAdministration]);
    }

    [Fact]
    public void A_view_names_a_page_its_own_way_through_a_label_key()
    {
        var occurrence = Definition(SystemMenuViewCatalog.Who).Groups.Single(g => g.Key == "qse8");

        occurrence.LabelKey.Should().Be("menu.who.group.qse8");
        occurrence.PageLabelKeys.Should().Contain("nonconformances", "menu.who.page.nonconformances");
    }

    [Fact]
    public void A_module_cannot_rename_a_page_it_does_not_hold()
    {
        var group = new MenuViewGroup("a", "nav.a", ["dashboard"],
            new Dictionary<string, string> { ["tasks"] = "menu.x.page.tasks" });

        var act = () => MenuView.CreateSystem("x", "X", [group]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("MNV-011");
    }

    [Fact]
    public void Renaming_a_page_counts_as_a_change_when_a_system_view_is_synchronised()
    {
        var view = MenuView.CreateSystem("x", "X", [new MenuViewGroup("a", "nav.a", ["dashboard"])]);
        var renamed = new MenuViewGroup("a", "nav.a", ["dashboard"],
            new Dictionary<string, string> { ["dashboard"] = "menu.x.page.dashboard" });

        view.SynchronizeWith("X", [renamed]).Should().BeTrue();
        view.SynchronizeWith("X", [renamed]).Should().BeFalse();
        view.Version.Should().Be(2);
    }

    [Fact]
    public void Assigning_a_view_to_a_client_records_it()
    {
        var clientId = Guid.CreateVersion7();
        var who = View(SystemMenuViewCatalog.Who);

        var navigation = TenantNavigation.Assign(clientId, who);

        navigation.ClientId.Should().Be(clientId);
        navigation.MenuViewId.Should().Be(who.Id);
        navigation.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<ClientMenuViewAssigned>()
            .Which.Should().Match<ClientMenuViewAssigned>(e =>
                e.ClientId == clientId && e.MenuViewId == who.Id && e.MenuViewCode == SystemMenuViewCatalog.Who);
    }

    [Fact]
    public void Moving_a_client_to_the_view_it_is_already_on_records_nothing()
    {
        var who = View(SystemMenuViewCatalog.Who);
        var iso = View(SystemMenuViewCatalog.Iso);
        var navigation = TenantNavigation.Assign(Guid.CreateVersion7(), who);
        navigation.ClearDomainEvents();

        navigation.ChangeTo(who).Should().BeFalse();
        navigation.DomainEvents.Should().BeEmpty();

        navigation.ChangeTo(iso).Should().BeTrue();
        navigation.MenuViewId.Should().Be(iso.Id);
        navigation.DomainEvents.Should().ContainSingle();
    }

    [Fact]
    public void An_assignment_needs_a_client()
    {
        var act = () => TenantNavigation.Assign(Guid.Empty, View(SystemMenuViewCatalog.Who));

        act.Should().Throw<DomainException>().Which.Code.Should().Be("MNV-020");
    }
}
