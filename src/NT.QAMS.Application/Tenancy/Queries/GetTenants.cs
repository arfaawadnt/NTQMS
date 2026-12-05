using Microsoft.EntityFrameworkCore;
using NT.QAMS.Application.Abstractions;
using NT.QAMS.Contracts.Tenancy;
using NT.QAMS.Domain.Navigation;

namespace NT.QAMS.Application.Tenancy.Queries;

/// <summary>Control-plane query: list tenants. Read side — no aggregates, no tracking.</summary>
public sealed record GetTenantsQuery : IQuery<IReadOnlyList<TenantDto>>;

public sealed class GetTenantsHandler(IAppDbContext db)
    : IQueryHandler<GetTenantsQuery, IReadOnlyList<TenantDto>>
{
    public async Task<IReadOnlyList<TenantDto>> Handle(
        GetTenantsQuery query, CancellationToken cancellationToken)
    {
        var views = await db.TenantNavigations.AsNoTracking()
            .Join(db.MenuViews.AsNoTracking(), n => n.MenuViewId, v => v.Id,
                (n, v) => new { n.ClientId, v.Code, v.Name, Customized = n.Customization != null })
            .ToDictionaryAsync(x => x.ClientId, cancellationToken);

        var tenants = await db.Tenants
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new { t.Id, Identifier = t.Slug.Value, t.Name, Status = t.Status.ToString(), t.CreatedAtUtc })
            .ToListAsync(cancellationToken);

        // A client without an assignment is on NT Standard.
        return tenants
            .Select(t => new TenantDto(
                t.Id,
                t.Identifier,
                t.Name,
                t.Status,
                t.CreatedAtUtc,
                views.TryGetValue(t.Id, out var view) ? view.Code : StandardMenuView.Code,
                view?.Name ?? StandardMenuView.Name,
                view?.Customized ?? false))
            .ToArray();
    }
}
