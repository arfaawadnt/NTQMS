using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using NT.QAMS.Application.Abstractions;
using NT.QAMS.Application.Navigation;
using NT.QAMS.Application.Tenancy.Queries;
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
}
