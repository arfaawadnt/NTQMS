using FluentAssertions;
using NT.QAMS.Domain.Navigation;
using NT.QAMS.SharedKernel.Primitives;
using Xunit;

namespace NT.QAMS.Domain.UnitTests.Navigation;

/// <summary>
/// A client's own arrangement of its menu: what the platform may save, how it is
/// resolved against the client's view, and how concurrent changes are caught.
/// </summary>
public class MenuCustomizationTests
{
    private const string Reason = "Requested by the client's quality manager.";

    private static MenuView View(string code)
    {
        var definition = SystemMenuViewCatalog.All.Single(v => v.Code == code);
        return MenuView.CreateSystem(definition.Code, definition.Name, definition.Groups);
    }

    /// <summary>The view's own arrangement expressed as a customization, ready to be altered.</summary>
    private static List<CustomMenuGroup> Layout(MenuView view) =>
        view.Groups
            .Select(g => new CustomMenuGroup(g.Key, null, g.Pages.Select(p => new CustomMenuItem(p)).ToList()))
            .ToList();

    private static CustomMenuGroup Without(CustomMenuGroup group, string page) =>
        group with { Items = group.Items.Where(i => i.Page != page).ToList() };

    private static CustomMenuGroup With(CustomMenuGroup group, CustomMenuItem item) =>
        group with { Items = [.. group.Items, item] };

    private static string CodeOf(Action act) => act.Should().Throw<DomainException>().Which.Code;

    [Fact]
    public void Without_a_customization_the_resolved_menu_is_the_view()
    {
        var who = View(SystemMenuViewCatalog.Who);

        var menu = MenuResolver.Resolve(who, null);

        menu.Groups.Select(g => g.Key).Should().Equal(who.Groups.Select(g => g.Key));
        menu.Groups.Single(g => g.Key == "qse8").Items.Single().LabelKey.Should().Be("menu.who.page.nonconformances");
        menu.Hidden.Select(i => i.Page.Key).Should().BeEquivalentTo(
            SystemMenuViewCatalog.All.Single(v => v.Code == SystemMenuViewCatalog.Who).Hidden);
        menu.Hidden.Select(i => i.Page.Key).Should().Contain(["incidents", "credentialing"]);
    }

    [Fact]
    public void A_page_can_be_moved_to_another_module_and_renamed_for_one_client()
    {
        var standard = View(StandardMenuView.Code);
        var layout = Layout(standard);
        var risk = layout.FindIndex(g => g.Key == PageCatalog.GroupRisk);
        var improvement = layout.FindIndex(g => g.Key == PageCatalog.GroupImprovement);
        layout[risk] = Without(layout[risk], "fmea");
        layout[improvement] = With(layout[improvement],
            new CustomMenuItem("fmea", new MenuLabel(" Failure analysis ", "تحليل الإخفاق", " ")));
        var navigation = TenantNavigation.Assign(Guid.CreateVersion7(), standard);

        navigation.Customize(standard, new MenuCustomization(layout, []), Reason, expectedRevision: 0);

        var menu = MenuResolver.Resolve(standard, navigation.Customization);
        menu.Groups.Single(g => g.Key == PageCatalog.GroupRisk).Items.Select(i => i.Page.Key).Should().NotContain("fmea");
        var moved = menu.Groups.Single(g => g.Key == PageCatalog.GroupImprovement).Items[^1];
        moved.Page.Key.Should().Be("fmea");
        moved.Label.Should().Be(new MenuLabel("Failure analysis", "تحليل الإخفاق", null));
        menu.Hidden.Should().BeEmpty();
        navigation.Revision.Should().Be(1);
        navigation.BaseViewVersion.Should().Be(standard.Version);
        navigation.ChangeReason.Should().Be(Reason);
        navigation.DomainEvents.OfType<ClientMenuCustomized>().Should().ContainSingle()
            .Which.Reason.Should().Be(Reason);
    }

    [Fact]
    public void A_new_module_needs_an_english_name_but_a_module_of_the_view_does_not()
    {
        var standard = View(StandardMenuView.Code);
        var layout = Layout(standard);
        layout.Add(new CustomMenuGroup("lab-safety", new MenuLabel(null, "سلامة المختبر", null), []));

        Action unnamed = () => MenuCustomizationRules.Validate(standard, new MenuCustomization(layout, []));
        CodeOf(unnamed).Should().Be("MNV-031");

        layout[^1] = layout[^1] with { Label = new MenuLabel("Lab safety", null, null) };
        var named = () => MenuCustomizationRules.Validate(standard, new MenuCustomization(layout, []));
        named.Should().NotThrow();
    }

    [Fact]
    public void A_client_only_module_resolves_without_a_label_key()
    {
        var standard = View(StandardMenuView.Code);
        var layout = Layout(standard);
        var resources = layout.FindIndex(g => g.Key == PageCatalog.GroupResources);
        layout[resources] = Without(layout[resources], "equipment");
        layout.Insert(1, new CustomMenuGroup("devices", new MenuLabel("Devices", null, null), [new CustomMenuItem("equipment")]));
        var validated = MenuCustomizationRules.Validate(standard, new MenuCustomization(layout, []));

        var devices = MenuResolver.Resolve(standard, validated).Groups[1];

        devices.Key.Should().Be("devices");
        devices.LabelKey.Should().BeNull();
        devices.Label!.En.Should().Be("Devices");
        devices.Items.Single().LabelKey.Should().Be("nav.equipment");
    }

    [Fact]
    public void A_hidden_page_leaves_the_menu_and_is_listed_as_hidden()
    {
        var standard = View(StandardMenuView.Code);
        var layout = Layout(standard);
        var clinical = layout.FindIndex(g => g.Key == PageCatalog.GroupClinical);
        layout[clinical] = Without(layout[clinical], "mortality-review");
        var validated = MenuCustomizationRules.Validate(standard, new MenuCustomization(layout, ["mortality-review"]));

        var menu = MenuResolver.Resolve(standard, validated);

        menu.Groups.SelectMany(g => g.Items).Select(i => i.Page.Key).Should().NotContain("mortality-review");
        menu.Hidden.Select(i => i.Page.Key).Should().Equal("mortality-review");
    }

    [Theory]
    [InlineData("users")]
    [InlineData("roles")]
    [InlineData("security-settings")]
    public void The_pages_a_client_administers_itself_with_cannot_be_left_out(string page)
    {
        var standard = View(StandardMenuView.Code);
        var layout = Layout(standard);
        var admin = layout.FindIndex(g => g.Key == PageCatalog.GroupAdministration);
        layout[admin] = Without(layout[admin], page);

        Action act = () => MenuCustomizationRules.Validate(standard, new MenuCustomization(layout, [page]));

        CodeOf(act).Should().Be("MNV-033");
    }

    [Fact]
    public void An_arrangement_is_refused_when_it_breaks_a_rule()
    {
        var standard = View(StandardMenuView.Code);
        string Validate(Action<List<CustomMenuGroup>> change, params string[] hidden)
        {
            var layout = Layout(standard);
            change(layout);
            return CodeOf(() => MenuCustomizationRules.Validate(standard, new MenuCustomization(layout, hidden)));
        }

        Validate(l => l.Clear()).Should().Be("MNV-005");
        Validate(l => l.Add(l[0])).Should().Be("MNV-007");
        Validate(l => l.Add(new CustomMenuGroup("Bad Key", new MenuLabel("X", null, null), []))).Should().Be("MNV-030");
        Validate(l => l[0] = With(l[0], new CustomMenuItem("no-such-page"))).Should().Be("MNV-008");
        Validate(l => l[1] = With(l[1], new CustomMenuItem("dashboard"))).Should().Be("MNV-009");
        Validate(_ => { }, "dashboard").Should().Be("MNV-032");
        Validate(l => l[0] = l[0] with { Label = new MenuLabel(new string('x', MenuLabel.MaxLength + 1), null, null) })
            .Should().Be("MNV-036");
    }

    [Fact]
    public void A_change_needs_a_reason_and_the_revision_it_was_prepared_from()
    {
        var standard = View(StandardMenuView.Code);
        var navigation = TenantNavigation.Assign(Guid.CreateVersion7(), standard);
        var customization = new MenuCustomization(Layout(standard), []);

        CodeOf(() => navigation.Customize(standard, customization, " ", 0)).Should().Be("MNV-034");
        CodeOf(() => navigation.Customize(standard, customization, new string('r', 501), 0)).Should().Be("MNV-035");
        CodeOf(() => navigation.Customize(standard, customization, Reason, 7)).Should().Be("MNV-409");
        CodeOf(() => navigation.Customize(View(SystemMenuViewCatalog.Who), customization, Reason, 0)).Should().Be("MNV-037");
        navigation.Customization.Should().BeNull();
        navigation.Revision.Should().Be(0);

        navigation.Customize(standard, customization, Reason, 0);
        CodeOf(() => navigation.Customize(standard, customization, Reason, 0)).Should().Be("MNV-409",
            "a second administrator still holding revision 0 must not overwrite the first");
    }

    [Fact]
    public void Resetting_returns_the_client_to_its_view_and_is_recorded()
    {
        var standard = View(StandardMenuView.Code);
        var navigation = TenantNavigation.Assign(Guid.CreateVersion7(), standard);
        CodeOf(() => navigation.ResetToView(standard, Reason, 0)).Should().Be("MNV-038");
        navigation.Customize(standard, new MenuCustomization(Layout(standard), []), Reason, 0);

        navigation.ResetToView(standard, "Client asked for the standard menu back.", 1);

        navigation.Customization.Should().BeNull();
        navigation.BaseViewVersion.Should().BeNull();
        navigation.Revision.Should().Be(2);
        navigation.DomainEvents.OfType<ClientMenuReset>().Should().ContainSingle();
    }

    [Fact]
    public void Moving_a_client_to_another_view_drops_the_arrangement_made_for_the_old_one()
    {
        var standard = View(StandardMenuView.Code);
        var navigation = TenantNavigation.Assign(Guid.CreateVersion7(), standard);
        navigation.Customize(standard, new MenuCustomization(Layout(standard), []), Reason, 0);

        navigation.ChangeTo(View(SystemMenuViewCatalog.Iso)).Should().BeTrue();

        navigation.Customization.Should().BeNull();
        navigation.Revision.Should().Be(2);
    }

    [Fact]
    public void A_page_released_after_a_client_was_customised_still_reaches_that_client()
    {
        // The client's arrangement was saved when the view did not yet have "fmea":
        // it neither places nor hides it.
        var standard = View(StandardMenuView.Code);
        var layout = Layout(standard);
        var risk = layout.FindIndex(g => g.Key == PageCatalog.GroupRisk);
        layout[risk] = Without(layout[risk], "fmea");
        var saved = new MenuCustomization(layout, []);

        var menu = MenuResolver.Resolve(standard, saved);

        menu.Groups.Single(g => g.Key == PageCatalog.GroupRisk).Items[^1].Page.Key.Should().Be("fmea");
        menu.Hidden.Should().BeEmpty();
    }

    [Fact]
    public void A_released_page_whose_module_the_client_removed_brings_the_module_back()
    {
        var standard = View(StandardMenuView.Code);
        var layout = Layout(standard).Where(g => g.Key != PageCatalog.GroupRisk).ToList();
        var saved = new MenuCustomization(layout, ["risks", "standards", "conflicts", "org-context"]);

        var menu = MenuResolver.Resolve(standard, saved);

        var restored = menu.Groups[^1];
        restored.Key.Should().Be(PageCatalog.GroupRisk);
        restored.LabelKey.Should().Be("nav.groupRisk");
        restored.Items.Select(i => i.Page.Key).Should().Equal("fmea");
    }
}
