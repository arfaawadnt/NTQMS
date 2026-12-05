using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NT.QAMS.Application.Abstractions;
using NT.QAMS.Application.Navigation;
using NT.QAMS.Application.Tenancy.Queries;
using NT.QAMS.Contracts.Navigation;
using NT.QAMS.Domain.Authorization;
using NT.QAMS.Domain.Navigation;
using NT.QAMS.Domain.Tenancy;
using NT.QAMS.Infrastructure.Persistence;
using NT.QAMS.SharedKernel.Primitives;
using Xunit;

namespace NT.QAMS.Application.UnitTests.Navigation;

/// <summary>
/// The caller's menu is the seeded view reduced to the pages their role is
/// offered, and the system-view seed is idempotent across restarts.
/// </summary>
public class NavigationHandlerTests
{
    private sealed class FakePrivileges : IUserPrivileges
    {
        public bool IsResolved => true;
        public bool IsPlatformAdmin => false;
        public Guid? RoleId => null;
        public string? RoleName => null;
        public IReadOnlySet<string> Permissions { get; init; } = new HashSet<string>();
        public IReadOnlySet<Guid> AllowedBranchIds => new HashSet<Guid>();
        public IReadOnlySet<Guid> AllowedDepartmentIds => new HashSet<Guid>();
        public bool HasBranchRestriction => false;
        public bool HasDepartmentRestriction => false;
        public string? PreferredLanguage => null;
        public bool Has(string permissionKey) => Permissions.Contains(permissionKey);
        public bool CanAccessBranch(Guid? branchId) => true;
        public bool CanAccessDepartment(Guid? departmentId) => true;
    }

    private static readonly FakeCurrentTenant Client = new() { TenantId = Guid.CreateVersion7() };

    private static AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"navigation-{Guid.NewGuid()}")
                .Options,
            Client);

    private static GetMyNavigationHandler MenuFor(AppDbContext db, IReadOnlySet<string> permissions) =>
        new(db, new FakePrivileges { Permissions = permissions }, Client);

    private static async Task<Tenant> AddClientAsync(AppDbContext db, string slug, Guid? id = null)
    {
        var tenant = Tenant.Provision(TenantSlug.Create(slug), slug);
        if (id is { } fixedId)
        {
            typeof(NT.QAMS.SharedKernel.Primitives.Entity).GetProperty(nameof(Tenant.Id))!.SetValue(tenant, fixedId);
        }

        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(CancellationToken.None);
        return tenant;
    }

    private static async Task SeedAsync(AppDbContext db)
    {
        (await SystemMenuViews.SeedAsync(db, CancellationToken.None)).Should().BeTrue();
        await db.SaveChangesAsync(CancellationToken.None);
    }

    [Fact]
    public async Task A_user_with_every_permission_is_offered_the_whole_standard_menu_in_order()
    {
        await using var db = NewContext();
        await SeedAsync(db);
        var handler = MenuFor(db, PermissionCatalog.AllKeys);

        var menu = await handler.Handle(new GetMyNavigationQuery(), CancellationToken.None);

        menu.ViewCode.Should().Be(StandardMenuView.Code);
        menu.ViewVersion.Should().Be(1);
        menu.Groups.Select(g => g.Key).Should().Equal(PageCatalog.StandardGroups.Select(g => g.Key));
        menu.Groups.SelectMany(g => g.Items).Select(i => i.Page)
            .Should().Equal(PageCatalog.Pages.Select(p => p.Key));
        menu.Groups.Single(g => g.Key == PageCatalog.GroupOverview).Items[0]
            .Should().Be(new Contracts.Navigation.NavigationItemDto("dashboard", "nav.dashboard"));
    }

    [Fact]
    public async Task Pages_that_need_a_permission_the_user_lacks_are_not_offered()
    {
        await using var db = NewContext();
        await SeedAsync(db);
        var usersView = PermissionCatalog.Key(PermissionCatalog.Users, PermissionAction.View);
        var handler = MenuFor(db, new HashSet<string> { usersView });

        var menu = await handler.Handle(new GetMyNavigationQuery(), CancellationToken.None);

        var offered = menu.Groups.SelectMany(g => g.Items).Select(i => i.Page).ToList();
        offered.Should().Contain("users");
        offered.Should().NotContain(["quality-analytics", "integration", "notification-rules", "mail-management",
            "compliance", "roles", "access-reviews"]);
        offered.Should().HaveCount(PageCatalog.Pages.Count(p => p.RequiredPermission is null) + 1);
    }

    [Fact]
    public async Task Without_a_seeded_view_the_query_reports_not_found()
    {
        await using var db = NewContext();
        var handler = MenuFor(db, new HashSet<string>());

        var act = () => handler.Handle(new GetMyNavigationQuery(), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("MNV-404");
    }

    [Fact]
    public async Task Seeding_twice_writes_once()
    {
        await using var db = NewContext();
        await SeedAsync(db);

        (await SystemMenuViews.SeedAsync(db, CancellationToken.None)).Should().BeFalse();
        (await db.MenuViews.CountAsync()).Should().Be(SystemMenuViewCatalog.All.Count);
        (await db.MenuViews.ToListAsync()).Should().OnlyContain(v => v.Version == 1 && v.IsSystem);
    }

    [Fact]
    public async Task A_client_on_the_who_view_gets_its_modules_names_and_hidden_pages()
    {
        await using var db = NewContext();
        await SeedAsync(db);
        var tenant = await AddClientAsync(db, "who-lab", Client.TenantId);
        await new AssignClientMenuViewHandler(db).Handle(
            new AssignClientMenuViewCommand(tenant.Id, SystemMenuViewCatalog.Who), CancellationToken.None);

        var menu = await MenuFor(db, PermissionCatalog.AllKeys).Handle(new GetMyNavigationQuery(), CancellationToken.None);

        menu.ViewCode.Should().Be(SystemMenuViewCatalog.Who);
        menu.Groups.Select(g => g.Key).Should().StartWith([PageCatalog.GroupOverview, "qse1", "qse2"]);
        menu.Groups.Single(g => g.Key == "qse8").Items.Should().Equal(
            new Contracts.Navigation.NavigationItemDto("nonconformances", "menu.who.page.nonconformances"));
        menu.Groups.Single(g => g.Key == "qse3").Items[0].LabelKey.Should().Be("nav.equipment", "an unrenamed page keeps its built-in name");
        menu.Groups.SelectMany(g => g.Items).Select(i => i.Page)
            .Should().NotContain(["incidents", "patient-safety", "infection-control", "mortality-review", "credentialing"]);
    }

    [Fact]
    public async Task Another_clients_assignment_does_not_change_this_clients_menu()
    {
        await using var db = NewContext();
        await SeedAsync(db);
        var other = await AddClientAsync(db, "other-lab");
        await new AssignClientMenuViewHandler(db).Handle(
            new AssignClientMenuViewCommand(other.Id, SystemMenuViewCatalog.Iso), CancellationToken.None);

        var menu = await MenuFor(db, PermissionCatalog.AllKeys).Handle(new GetMyNavigationQuery(), CancellationToken.None);

        menu.ViewCode.Should().Be(StandardMenuView.Code);
    }

    [Fact]
    public async Task Reassigning_a_client_replaces_its_view_and_keeps_one_record()
    {
        await using var db = NewContext();
        await SeedAsync(db);
        var tenant = await AddClientAsync(db, "lab");
        var handler = new AssignClientMenuViewHandler(db);

        await handler.Handle(new AssignClientMenuViewCommand(tenant.Id, SystemMenuViewCatalog.Who), CancellationToken.None);
        await handler.Handle(new AssignClientMenuViewCommand(tenant.Id, " GAHAR "), CancellationToken.None);

        var gahar = await db.MenuViews.SingleAsync(v => v.Code == SystemMenuViewCatalog.Gahar);
        (await db.TenantNavigations.SingleAsync()).MenuViewId.Should().Be(gahar.Id);

        var tenants = await new GetTenantsHandler(db).Handle(new GetTenantsQuery(), CancellationToken.None);
        tenants.Single().MenuViewCode.Should().Be(SystemMenuViewCatalog.Gahar);
    }

    [Fact]
    public async Task Assigning_an_unknown_view_or_an_unknown_client_is_refused()
    {
        await using var db = NewContext();
        await SeedAsync(db);
        var tenant = await AddClientAsync(db, "lab");
        var handler = new AssignClientMenuViewHandler(db);

        var unknownView = () => handler.Handle(new AssignClientMenuViewCommand(tenant.Id, "jci"), CancellationToken.None);
        var unknownClient = () => handler.Handle(
            new AssignClientMenuViewCommand(Guid.CreateVersion7(), SystemMenuViewCatalog.Who), CancellationToken.None);

        (await unknownView.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("MNV-021");
        (await unknownClient.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("TENANT-404");
        (await db.TenantNavigations.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task The_view_list_shows_every_page_and_counts_unassigned_clients_under_the_standard_view()
    {
        await using var db = NewContext();
        await SeedAsync(db);
        await AddClientAsync(db, "lab-a");
        var labB = await AddClientAsync(db, "lab-b");
        await new AssignClientMenuViewHandler(db).Handle(
            new AssignClientMenuViewCommand(labB.Id, SystemMenuViewCatalog.Iso), CancellationToken.None);

        var views = await new GetMenuViewsHandler(db).Handle(new GetMenuViewsQuery(), CancellationToken.None);

        views.Select(v => v.Code).First().Should().Be(StandardMenuView.Code);
        views.Single(v => v.Code == StandardMenuView.Code).AssignedClients.Should().Be(1);
        views.Single(v => v.Code == SystemMenuViewCatalog.Iso).AssignedClients.Should().Be(1);
        views.Single(v => v.Code == SystemMenuViewCatalog.Who).AssignedClients.Should().Be(0);
        views.Single(v => v.Code == SystemMenuViewCatalog.Gahar).Groups.SelectMany(g => g.Items)
            .Should().HaveCount(PageCatalog.Pages.Count);
    }

    private const string Reason = "Requested by the client's quality manager.";

    /// <summary>The designer's payload: the client's current arrangement, ready to be altered and saved back.</summary>
    private static List<CustomMenuGroupRequest> Editable(ClientNavigationDto navigation) =>
        navigation.Groups
            .Select(g => new CustomMenuGroupRequest(
                g.Key, g.Label, g.Items.Select(i => new CustomMenuItemRequest(i.Page, i.Label)).ToList()))
            .ToList();

    private static CustomMenuGroupRequest Without(CustomMenuGroupRequest group, string page) =>
        group with { Items = group.Items.Where(i => i.Page != page).ToList() };

    [Fact]
    public async Task A_client_never_assigned_a_view_opens_in_the_designer_on_the_standard_view()
    {
        await using var db = NewContext();
        await SeedAsync(db);
        var tenant = await AddClientAsync(db, "lab");

        var navigation = await new GetClientNavigationHandler(db).Handle(
            new GetClientNavigationQuery(tenant.Id), CancellationToken.None);

        navigation.ViewCode.Should().Be(StandardMenuView.Code);
        navigation.IsCustomized.Should().BeFalse();
        navigation.Revision.Should().Be(0);
        navigation.Hidden.Should().BeEmpty();
        navigation.Groups.SelectMany(g => g.Items).Should().HaveCount(PageCatalog.Pages.Count);
        navigation.AlwaysOffered.Should().BeEquivalentTo(["users", "roles", "security-settings"]);
    }

    [Fact]
    public async Task A_saved_arrangement_changes_that_clients_menu_and_no_other()
    {
        await using var db = NewContext();
        await SeedAsync(db);
        var tenant = await AddClientAsync(db, "lab", Client.TenantId);
        var other = await AddClientAsync(db, "other-lab");
        var designer = new GetClientNavigationHandler(db);
        var opened = await designer.Handle(new GetClientNavigationQuery(tenant.Id), CancellationToken.None);

        var groups = Editable(opened);
        var risk = groups.FindIndex(g => g.Key == PageCatalog.GroupRisk);
        var improvement = groups.FindIndex(g => g.Key == PageCatalog.GroupImprovement);
        var clinical = groups.FindIndex(g => g.Key == PageCatalog.GroupClinical);
        groups[risk] = Without(groups[risk], "fmea");
        groups[improvement] = groups[improvement] with
        {
            Items = [.. groups[improvement].Items, new CustomMenuItemRequest("fmea", new MenuLabelDto("Failure analysis", "تحليل الإخفاق", null))],
        };
        groups[clinical] = Without(groups[clinical], "mortality-review");

        await new CustomizeClientMenuHandler(db).Handle(
            new CustomizeClientMenuCommand(tenant.Id, groups, ["mortality-review"], Reason, opened.Revision),
            CancellationToken.None);

        var menu = await MenuFor(db, PermissionCatalog.AllKeys).Handle(new GetMyNavigationQuery(), CancellationToken.None);
        menu.Groups.Single(g => g.Key == PageCatalog.GroupImprovement).Items[^1]
            .Should().Be(new NavigationItemDto("fmea", "nav.fmea", new MenuLabelDto("Failure analysis", "تحليل الإخفاق", null)));
        menu.Groups.SelectMany(g => g.Items).Select(i => i.Page).Should().NotContain("mortality-review");

        var reopened = await designer.Handle(new GetClientNavigationQuery(tenant.Id), CancellationToken.None);
        reopened.IsCustomized.Should().BeTrue();
        reopened.Revision.Should().Be(1);
        reopened.ChangeReason.Should().Be(Reason);
        reopened.Hidden.Select(i => i.Page).Should().Equal("mortality-review");

        var untouched = await designer.Handle(new GetClientNavigationQuery(other.Id), CancellationToken.None);
        untouched.IsCustomized.Should().BeFalse();
        untouched.Groups.Single(g => g.Key == PageCatalog.GroupRisk).Items.Select(i => i.Page).Should().Contain("fmea");

        var tenants = await new GetTenantsHandler(db).Handle(new GetTenantsQuery(), CancellationToken.None);
        tenants.Single(t => t.Id == tenant.Id).MenuCustomized.Should().BeTrue();
        tenants.Single(t => t.Id == other.Id).MenuCustomized.Should().BeFalse();
    }

    [Fact]
    public async Task A_save_prepared_from_an_older_revision_is_refused_and_changes_nothing()
    {
        await using var db = NewContext();
        await SeedAsync(db);
        var tenant = await AddClientAsync(db, "lab");
        var opened = await new GetClientNavigationHandler(db).Handle(
            new GetClientNavigationQuery(tenant.Id), CancellationToken.None);
        var handler = new CustomizeClientMenuHandler(db);
        await handler.Handle(
            new CustomizeClientMenuCommand(tenant.Id, Editable(opened), [], Reason, opened.Revision), CancellationToken.None);

        var stale = () => handler.Handle(
            new CustomizeClientMenuCommand(tenant.Id, Editable(opened), [], "Second administrator.", opened.Revision),
            CancellationToken.None);

        (await stale.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("MNV-409");
        (await db.TenantNavigations.AsNoTracking().SingleAsync()).ChangeReason.Should().Be(Reason);
    }

    [Fact]
    public async Task Resetting_gives_the_client_its_view_back()
    {
        await using var db = NewContext();
        await SeedAsync(db);
        var tenant = await AddClientAsync(db, "lab", Client.TenantId);
        var designer = new GetClientNavigationHandler(db);
        var opened = await designer.Handle(new GetClientNavigationQuery(tenant.Id), CancellationToken.None);
        var groups = Editable(opened);
        var clinical = groups.FindIndex(g => g.Key == PageCatalog.GroupClinical);
        groups[clinical] = Without(groups[clinical], "mortality-review");
        await new CustomizeClientMenuHandler(db).Handle(
            new CustomizeClientMenuCommand(tenant.Id, groups, ["mortality-review"], Reason, 0), CancellationToken.None);

        await new ResetClientMenuHandler(db).Handle(
            new ResetClientMenuCommand(tenant.Id, "Client asked for the standard menu back.", 1), CancellationToken.None);

        var menu = await MenuFor(db, PermissionCatalog.AllKeys).Handle(new GetMyNavigationQuery(), CancellationToken.None);
        menu.Groups.SelectMany(g => g.Items).Select(i => i.Page).Should().Equal(PageCatalog.Pages.Select(p => p.Key));
        (await designer.Handle(new GetClientNavigationQuery(tenant.Id), CancellationToken.None)).IsCustomized.Should().BeFalse();
    }

    [Fact]
    public async Task The_designer_and_a_save_refuse_a_client_that_does_not_exist()
    {
        await using var db = NewContext();
        await SeedAsync(db);
        var missing = Guid.CreateVersion7();

        var open = () => new GetClientNavigationHandler(db).Handle(new GetClientNavigationQuery(missing), CancellationToken.None);
        var save = () => new CustomizeClientMenuHandler(db).Handle(
            new CustomizeClientMenuCommand(missing, [], [], Reason, 0), CancellationToken.None);

        (await open.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("TENANT-404");
        (await save.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("TENANT-404");
    }
}
