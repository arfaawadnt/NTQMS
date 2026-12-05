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
    /// The view's modules with the pages <paramref name="isOffered"/> accepts, each
    /// under the view's own name where it has one. Modules left empty are dropped.
    /// </summary>
    public static IReadOnlyList<NavigationGroupDto> Project(MenuView view, Func<PageDefinition, bool> isOffered) =>
        view.Groups
            .Select(group => new NavigationGroupDto(
                group.Key,
                group.LabelKey,
                group.Pages
                    .Select(PageCatalog.Find)
                    .OfType<PageDefinition>()
                    .Where(isOffered)
                    .Select(page => new NavigationItemDto(
                        page.Key,
                        group.PageLabelKeys?.GetValueOrDefault(page.Key) ?? page.LabelKey))
                    .ToArray()))
            .Where(group => group.Items.Count > 0)
            .ToArray();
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
        var assigned = tenant.TenantId is { } clientId
            ? await db.TenantNavigations.AsNoTracking()
                .Where(n => n.ClientId == clientId)
                .Join(db.MenuViews.AsNoTracking(), n => n.MenuViewId, v => v.Id, (_, v) => v)
                .SingleOrDefaultAsync(ct)
            : null;

        // A client nobody has assigned a view to is on NT Standard.
        var view = assigned
            ?? await db.MenuViews.AsNoTracking().SingleOrDefaultAsync(v => v.Code == StandardMenuView.Code, ct)
            ?? throw new DomainException("MNV-404", "No menu view is available yet.");

        return new NavigationDto(view.Code, view.Version, MenuViewProjection.Project(view, IsOffered));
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
                MenuViewProjection.Project(v, _ => true)))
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
