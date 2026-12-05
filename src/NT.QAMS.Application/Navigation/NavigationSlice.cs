using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NT.QAMS.Application.Abstractions;
using NT.QAMS.Contracts.Navigation;
using NT.QAMS.Domain.IdentityAccess;
using NT.QAMS.Domain.Navigation;
using NT.QAMS.SharedKernel.Primitives;

namespace NT.QAMS.Application.Navigation;

/// <summary>
/// Keeps the menu views the platform ships in step with their code definitions.
/// Idempotent: a restart of an unchanged build writes nothing.
/// </summary>
public static class SystemMenuViews
{
    /// <summary>
    /// Creates each shipped view that is missing and re-synchronises the others
    /// when a release has added, moved, renamed or removed a page. Returns true
    /// when the caller has something to save.
    /// </summary>
    public static async Task<bool> SeedAsync(IAppDbContext db, CancellationToken cancellationToken)
    {
        var existing = await db.MenuViews
            .Where(v => v.IsSystem)
            .ToDictionaryAsync(v => v.Code, StringComparer.Ordinal, cancellationToken);

        var changed = false;
        foreach (var definition in SystemMenuViewCatalog.All)
        {
            if (existing.TryGetValue(definition.Code, out var view))
            {
                changed |= view.SynchronizeWith(definition.Name, definition.Groups);
                continue;
            }

            db.MenuViews.Add(MenuView.CreateSystem(definition.Code, definition.Name, definition.Groups));
            changed = true;
        }

        return changed;
    }
}

/// <summary>Turns a view's stored arrangement into the shape the SPA draws.</summary>
internal static class MenuViewProjection
{
    /// <summary>
    /// The resolved modules with the pages <paramref name="isOffered"/> accepts.
    /// Modules left empty are dropped unless <paramref name="keepEmpty"/> — the
    /// designer shows them, a user's sidebar does not.
    /// </summary>
    public static IReadOnlyList<NavigationGroupDto> Project(
        ResolvedMenu menu, Func<PageDefinition, bool> isOffered, bool keepEmpty = false) =>
        menu.Groups
            .Select(group => new NavigationGroupDto(
                group.Key,
                group.LabelKey,
                group.Items.Where(item => isOffered(item.Page)).Select(Item).ToArray(),
                Label(group.Label)))
            .Where(group => keepEmpty || group.Items.Count > 0)
            .ToArray();

    public static NavigationItemDto Item(ResolvedMenuItem item) =>
        new(item.Page.Key, item.LabelKey, Label(item.Label));

    public static MenuLabel? Label(MenuLabelDto? label) =>
        label is null ? null : new MenuLabel(label.En, label.Ar, label.Fr);

    private static MenuLabelDto? Label(MenuLabel? label) =>
        label is null ? null : new MenuLabelDto(label.En, label.Ar, label.Fr);
}

/// <summary>
/// The signed-in actor's own menu: their client's menu view, reduced to the pages
/// their role is offered. The server resolves it so that one definition drives
/// every device; the SPA only draws it.
/// </summary>
public sealed record GetMyNavigationQuery : IQuery<NavigationDto>;

public sealed class GetMyNavigationHandler(IAppDbContext db, IUserPrivileges privileges, ICurrentTenant tenant)
    : IQueryHandler<GetMyNavigationQuery, NavigationDto>
{
    public async Task<NavigationDto> Handle(GetMyNavigationQuery q, CancellationToken ct)
    {
        var navigation = tenant.TenantId is { } clientId
            ? await db.TenantNavigations.AsNoTracking().SingleOrDefaultAsync(n => n.ClientId == clientId, ct)
            : null;
        var view = await ClientMenu.ViewOfAsync(db, navigation, ct);
        var menu = MenuResolver.Resolve(view, navigation?.Customization);

        return new NavigationDto(view.Code, view.Version, MenuViewProjection.Project(menu, IsOffered));
    }

    /// <summary>
    /// A page is offered when it needs no permission or the actor holds the one it
    /// needs. Affordance only: every endpoint behind the page enforces its own.
    /// </summary>
    private bool IsOffered(PageDefinition page) =>
        page.RequiredPermission is null || privileges.Has(page.RequiredPermission);
}

/// <summary>Control-plane query: every menu view, with its full arrangement and how many clients are on it.</summary>
public sealed record GetMenuViewsQuery : IQuery<IReadOnlyList<MenuViewDto>>;

public sealed class GetMenuViewsHandler(IAppDbContext db)
    : IQueryHandler<GetMenuViewsQuery, IReadOnlyList<MenuViewDto>>
{
    public async Task<IReadOnlyList<MenuViewDto>> Handle(GetMenuViewsQuery q, CancellationToken ct)
    {
        var views = await db.MenuViews.AsNoTracking().ToListAsync(ct);
        var assigned = await db.TenantNavigations.AsNoTracking()
            .GroupBy(n => n.MenuViewId)
            .Select(g => new { MenuViewId = g.Key, Clients = g.Count() })
            .ToDictionaryAsync(g => g.MenuViewId, g => g.Clients, ct);

        // Clients without an assignment are on NT Standard, so they count there.
        var unassigned = await db.Tenants.CountAsync(ct) - assigned.Values.Sum();

        return views
            .OrderByDescending(v => v.Code == StandardMenuView.Code)
            .ThenBy(v => v.Name, StringComparer.Ordinal)
            .Select(v => new MenuViewDto(
                v.Id,
                v.Code,
                v.Name,
                v.IsSystem,
                v.Version,
                assigned.GetValueOrDefault(v.Id) + (v.Code == StandardMenuView.Code ? unassigned : 0),
                MenuViewProjection.Project(MenuResolver.Resolve(v, null), _ => true)))
            .ToArray();
    }
}

/// <summary>
/// Control-plane command: put a client on a menu view. The client's users see the
/// new menu the next time the application loads; nothing else about the client
/// changes — the same pages, permissions and records.
/// </summary>
[RequireRole(UserRole.PlatformAdmin)]
public sealed record AssignClientMenuViewCommand(Guid ClientId, string MenuViewCode) : ICommand;

public sealed class AssignClientMenuViewValidator : AbstractValidator<AssignClientMenuViewCommand>
{
    public AssignClientMenuViewValidator()
    {
        RuleFor(x => x.ClientId).NotEmpty();
        RuleFor(x => x.MenuViewCode).NotEmpty().MaximumLength(MenuView.MaxCodeLength);
    }
}

public sealed class AssignClientMenuViewHandler(IAppDbContext db) : ICommandHandler<AssignClientMenuViewCommand>
{
    public async Task Handle(AssignClientMenuViewCommand command, CancellationToken ct)
    {
        if (!await db.Tenants.AnyAsync(t => t.Id == command.ClientId, ct))
        {
            throw new DomainException("TENANT-404", "Tenant not found.");
        }

        var view = await MenuViewLookup.ByCodeAsync(db, command.MenuViewCode, ct);
        var navigation = await db.TenantNavigations.SingleOrDefaultAsync(n => n.ClientId == command.ClientId, ct);

        if (navigation is null)
        {
            db.TenantNavigations.Add(TenantNavigation.Assign(command.ClientId, view));
        }
        else if (!navigation.ChangeTo(view))
        {
            return;
        }

        await db.SaveChangesAsync(ct);
    }
}

/// <summary>Finds the view a platform administrator named, or says plainly that there is none.</summary>
public static class MenuViewLookup
{
    public static async Task<MenuView> ByCodeAsync(IAppDbContext db, string code, CancellationToken ct)
    {
        var normalized = code.Trim().ToLowerInvariant();
        return await db.MenuViews.SingleOrDefaultAsync(v => v.Code == normalized, ct)
            ?? throw new DomainException("MNV-021", $"There is no menu view '{normalized}'.");
    }

    /// <summary>
    /// Puts a client that is being provisioned on its starting view. It adds to the
    /// caller's unit of work and saves nothing, so the assignment commits or rolls
    /// back with the tenant itself — the same arrangement as the starter roles and
    /// lists.
    /// </summary>
    public static async Task AssignInitialAsync(IAppDbContext db, Guid clientId, string code, CancellationToken ct)
    {
        var view = await ByCodeAsync(db, code, ct);
        db.TenantNavigations.Add(TenantNavigation.Assign(clientId, view));
    }
}

/// <summary>Loads what a client's menu is resolved from.</summary>
internal static class ClientMenu
{
    /// <summary>The view a client is on: the one assigned, or NT Standard when none was.</summary>
    public static async Task<MenuView> ViewOfAsync(IAppDbContext db, TenantNavigation? navigation, CancellationToken ct) =>
        (navigation is null
            ? await db.MenuViews.AsNoTracking().SingleOrDefaultAsync(v => v.Code == StandardMenuView.Code, ct)
            : await db.MenuViews.AsNoTracking().SingleOrDefaultAsync(v => v.Id == navigation.MenuViewId, ct))
        ?? throw new DomainException("MNV-404", "No menu view is available yet.");

    /// <summary>
    /// The client's navigation record for a change. A client still on NT Standard
    /// by default has none, so one is opened for it on that view.
    /// </summary>
    public static async Task<(TenantNavigation Navigation, MenuView View)> ForChangeAsync(
        IAppDbContext db, Guid clientId, CancellationToken ct)
    {
        if (!await db.Tenants.AnyAsync(t => t.Id == clientId, ct))
        {
            throw new DomainException("TENANT-404", "Tenant not found.");
        }

        var navigation = await db.TenantNavigations.SingleOrDefaultAsync(n => n.ClientId == clientId, ct);
        var view = await ViewOfAsync(db, navigation, ct);
        if (navigation is null)
        {
            navigation = TenantNavigation.Assign(clientId, view);
            db.TenantNavigations.Add(navigation);
        }

        return (navigation, view);
    }
}

/// <summary>Control-plane query: one client's menu as the designer opens it.</summary>
public sealed record GetClientNavigationQuery(Guid ClientId) : IQuery<ClientNavigationDto>;

public sealed class GetClientNavigationHandler(IAppDbContext db)
    : IQueryHandler<GetClientNavigationQuery, ClientNavigationDto>
{
    public async Task<ClientNavigationDto> Handle(GetClientNavigationQuery q, CancellationToken ct)
    {
        var client = await db.Tenants.AsNoTracking()
            .Where(t => t.Id == q.ClientId)
            .Select(t => new { t.Id, t.Name })
            .SingleOrDefaultAsync(ct)
            ?? throw new DomainException("TENANT-404", "Tenant not found.");

        var navigation = await db.TenantNavigations.AsNoTracking().SingleOrDefaultAsync(n => n.ClientId == q.ClientId, ct);
        var view = await ClientMenu.ViewOfAsync(db, navigation, ct);
        var menu = MenuResolver.Resolve(view, navigation?.Customization);

        return new ClientNavigationDto(
            client.Id,
            client.Name,
            view.Code,
            view.Name,
            view.Version,
            navigation?.Customization is not null,
            navigation?.BaseViewVersion,
            navigation?.Revision ?? 0,
            navigation?.ChangeReason,
            MenuViewProjection.Project(menu, _ => true, keepEmpty: true),
            menu.Hidden.Select(MenuViewProjection.Item).ToArray(),
            PageCatalog.AlwaysOffered);
    }
}

/// <summary>
/// Control-plane command: save one client's own arrangement of its menu — module
/// and page names, order, which module a page sits in, and which pages are left
/// out. Other clients on the same view are unaffected, and nothing but the menu
/// changes: routes, permissions and records stay as they are.
/// </summary>
[RequireRole(UserRole.PlatformAdmin)]
public sealed record CustomizeClientMenuCommand(
    Guid ClientId,
    IReadOnlyList<CustomMenuGroupRequest> Groups,
    IReadOnlyList<string> Hidden,
    string Reason,
    int Revision) : ICommand;

public sealed class CustomizeClientMenuValidator : AbstractValidator<CustomizeClientMenuCommand>
{
    public CustomizeClientMenuValidator()
    {
        RuleFor(x => x.ClientId).NotEmpty();
        RuleFor(x => x.Groups).NotEmpty();
        RuleForEach(x => x.Groups).NotNull().ChildRules(group =>
        {
            group.RuleFor(g => g.Key).NotEmpty();
            group.RuleFor(g => g.Items).NotNull();
        });
        RuleFor(x => x.Hidden).NotNull();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(MenuCustomizationRules.MaxReasonLength);
    }
}

public sealed class CustomizeClientMenuHandler(IAppDbContext db) : ICommandHandler<CustomizeClientMenuCommand>
{
    public async Task Handle(CustomizeClientMenuCommand command, CancellationToken ct)
    {
        var (navigation, view) = await ClientMenu.ForChangeAsync(db, command.ClientId, ct);

        var customization = new MenuCustomization(
            command.Groups
                .Select(group => new CustomMenuGroup(
                    group.Key,
                    MenuViewProjection.Label(group.Label),
                    group.Items.Select(item => new CustomMenuItem(item.Page, MenuViewProjection.Label(item.Label))).ToArray()))
                .ToArray(),
            command.Hidden);

        navigation.Customize(view, customization, command.Reason, command.Revision);
        await db.SaveChangesAsync(ct);
    }
}

/// <summary>Control-plane command: discard a client's own arrangement so it follows its view again.</summary>
[RequireRole(UserRole.PlatformAdmin)]
public sealed record ResetClientMenuCommand(Guid ClientId, string Reason, int Revision) : ICommand;

public sealed class ResetClientMenuValidator : AbstractValidator<ResetClientMenuCommand>
{
    public ResetClientMenuValidator()
    {
        RuleFor(x => x.ClientId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(MenuCustomizationRules.MaxReasonLength);
    }
}

public sealed class ResetClientMenuHandler(IAppDbContext db) : ICommandHandler<ResetClientMenuCommand>
{
    public async Task Handle(ResetClientMenuCommand command, CancellationToken ct)
    {
        var (navigation, view) = await ClientMenu.ForChangeAsync(db, command.ClientId, ct);

        navigation.ResetToView(view, command.Reason, command.Revision);
        await db.SaveChangesAsync(ct);
    }
}
