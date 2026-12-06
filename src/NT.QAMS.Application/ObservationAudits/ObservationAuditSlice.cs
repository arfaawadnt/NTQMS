using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NT.QAMS.Application.Abstractions;
using NT.QAMS.Contracts.ObservationAudits;
using NT.QAMS.Domain.Authorization;
using NT.QAMS.Domain.ObservationAudits;
using NT.QAMS.SharedKernel.Abstractions;
using NT.QAMS.SharedKernel.Primitives;

namespace NT.QAMS.Application.ObservationAudits;

// ── Commands ─────────────────────────────────────────────────────────────────

[RequirePermissionPolicy(PermissionCatalog.ObservationAudits, PermissionAction.Create)]
public sealed record RecordObservationAuditCommand(
    string ToolCode, string Unit, DateOnly ObservedOn, IReadOnlyList<ObservationCount> Counts,
    string? Notes, Guid? DepartmentId) : ICommand<Guid>;

public sealed class RecordObservationAuditValidator : AbstractValidator<RecordObservationAuditCommand>
{
    public RecordObservationAuditValidator()
    {
        RuleFor(x => x.ToolCode).NotEmpty();
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(ObservationAudit.MaxUnitLength);
        RuleFor(x => x.Notes).MaximumLength(ObservationAudit.MaxNotesLength);
        RuleFor(x => x.Counts).NotNull();
    }
}

public sealed class RecordObservationAuditHandler(
    IAppDbContext db, ICurrentTenant tenant, ICurrentUser user, IClock clock, IReferenceNumberGenerator refs)
    : ICommandHandler<RecordObservationAuditCommand, Guid>
{
    private const string RefPrefix = "OBS";

    public async Task<Guid> Handle(RecordObservationAuditCommand c, CancellationToken ct)
    {
        var tenantId = tenant.TenantId ?? throw new DomainException("TENANT-000", "A tenant context is required.");
        var actor = user.UserId ?? throw new DomainException("AUTH-003", "An authenticated user is required.");
        var tool = ObservationToolCatalog.Find(c.ToolCode)
            ?? throw new DomainException("OBS-404", "There is no such observation tool.");

        // The server clock is UTC; a client east of it is already on the next calendar day.
        var latestDate = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime).AddDays(1);

        var auditRef = await refs.NextAsync(tenantId, RefPrefix, ct);
        var audit = ObservationAudit.Record(
            auditRef, tool, c.Unit, c.ObservedOn, latestDate, actor, c.Counts, c.Notes, c.DepartmentId);
        db.ObservationAudits.Add(audit);
        await db.SaveChangesAsync(ct);
        return audit.Id;
    }
}

[RequirePermissionPolicy(PermissionCatalog.ObservationAudits, PermissionAction.Void)]
public sealed record VoidObservationAuditCommand(Guid AuditId, string Reason) : ICommand;

public sealed class VoidObservationAuditValidator : AbstractValidator<VoidObservationAuditCommand>
{
    public VoidObservationAuditValidator() =>
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(ObservationAudit.MaxReasonLength);
}

public sealed class VoidObservationAuditHandler(IAppDbContext db, ICurrentUser user, IClock clock)
    : ICommandHandler<VoidObservationAuditCommand>
{
    public async Task Handle(VoidObservationAuditCommand c, CancellationToken ct)
    {
        var actor = user.UserId ?? throw new DomainException("AUTH-003", "An authenticated user is required.");
        var audit = await db.ObservationAudits.SingleOrDefaultAsync(a => a.Id == c.AuditId, ct)
            ?? throw new DomainException("OBS-404", "Observation audit not found.");
        audit.Void(actor, c.Reason, clock.UtcNow);
        await db.SaveChangesAsync(ct);
    }
}

// ── Queries ──────────────────────────────────────────────────────────────────

public sealed record GetObservationToolsQuery : IQuery<IReadOnlyList<ObservationToolDto>>;

public sealed class GetObservationToolsHandler : IQueryHandler<GetObservationToolsQuery, IReadOnlyList<ObservationToolDto>>
{
    public Task<IReadOnlyList<ObservationToolDto>> Handle(GetObservationToolsQuery q, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ObservationToolDto>>(
            ObservationToolCatalog.All.Select(t => new ObservationToolDto(t.Code, t.Criteria)).ToList());
}

public sealed record GetObservationAuditsQuery(
    string? ToolCode = null, string? Unit = null, string? Status = null,
    int Page = 1, int PageSize = PageRequest.DefaultPageSize)
    : IQuery<Contracts.Common.PagedResponse<ObservationAuditListItemDto>>;

public sealed class GetObservationAuditsHandler(IAppDbContext db)
    : IQueryHandler<GetObservationAuditsQuery, Contracts.Common.PagedResponse<ObservationAuditListItemDto>>
{
    public async Task<Contracts.Common.PagedResponse<ObservationAuditListItemDto>> Handle(
        GetObservationAuditsQuery q, CancellationToken ct)
    {
        var query = db.ObservationAudits.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q.ToolCode))
        {
            query = query.Where(a => a.ToolCode == q.ToolCode);
        }

        if (!string.IsNullOrWhiteSpace(q.Unit))
        {
            var unit = q.Unit.Trim();
            query = query.Where(a => a.Unit == unit);
        }

        if (!string.IsNullOrWhiteSpace(q.Status))
        {
            query = query.Where(a => a.Status.ToString() == q.Status);
        }

        return await query
            .OrderByDescending(a => a.ObservedOn).ThenByDescending(a => a.AuditRef)
            .Select(a => new ObservationAuditListItemDto(
                a.Id, a.AuditRef, a.ToolCode, a.Unit, a.ObservedOn, a.Opportunities, a.Compliant,
                a.Opportunities == 0 ? null : (decimal?)Math.Round(a.Compliant * 100m / a.Opportunities, 1),
                a.Status.ToString()))
            .ToPagedAsync(PageRequest.Normalized(q.Page, q.PageSize), ct);
    }
}

public sealed record GetObservationAuditByIdQuery(Guid AuditId) : IQuery<ObservationAuditDetailDto>;

public sealed class GetObservationAuditByIdHandler(IAppDbContext db)
    : IQueryHandler<GetObservationAuditByIdQuery, ObservationAuditDetailDto>
{
    public async Task<ObservationAuditDetailDto> Handle(GetObservationAuditByIdQuery q, CancellationToken ct)
    {
        var a = await db.ObservationAudits.AsNoTracking().Include(x => x.Lines)
                .SingleOrDefaultAsync(x => x.Id == q.AuditId, ct)
            ?? throw new DomainException("OBS-404", "Observation audit not found.");

        var observer = await db.Users.AsNoTracking()
            .Where(u => u.Id == a.ObserverUserId).Select(u => u.DisplayName).SingleOrDefaultAsync(ct);

        // Lines read back in the tool's own order, not insertion order.
        var order = ObservationToolCatalog.Find(a.ToolCode)?.Criteria.ToList() ?? [];
        var counts = a.Lines
            .OrderBy(l => order.IndexOf(l.CriterionKey))
            .Select(l => new ObservationCountDto(l.CriterionKey, l.Opportunities, l.Compliant))
            .ToList();

        return new ObservationAuditDetailDto(
            a.Id, a.AuditRef, a.ToolCode, a.Unit, a.DepartmentId, a.ObservedOn, a.ObserverUserId, observer,
            a.Notes, a.Opportunities, a.Compliant, a.CompliancePercent, a.Status.ToString(),
            a.VoidReason, a.VoidedAtUtc, counts);
    }
}

/// <summary>
/// Compliance of one tool by unit and calendar month, and by criterion, over the
/// last <c>Months</c> whole months up to and including the current one.
/// </summary>
public sealed record GetObservationComplianceQuery(string ToolCode, int Months = GetObservationComplianceQuery.DefaultMonths)
    : IQuery<ObservationComplianceDto>
{
    public const int DefaultMonths = 12;
    public const int MaxMonths = 36;
}

public sealed class GetObservationComplianceHandler(IAppDbContext db, IClock clock)
    : IQueryHandler<GetObservationComplianceQuery, ObservationComplianceDto>
{
    public async Task<ObservationComplianceDto> Handle(GetObservationComplianceQuery q, CancellationToken ct)
    {
        var tool = ObservationToolCatalog.Find(q.ToolCode)
            ?? throw new DomainException("OBS-404", "There is no such observation tool.");

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var months = Math.Clamp(q.Months, 1, GetObservationComplianceQuery.MaxMonths);
        var from = new DateOnly(today.Year, today.Month, 1).AddMonths(-(months - 1));
        var to = new DateOnly(today.Year, today.Month, 1).AddMonths(1).AddDays(-1);

        var audits = await db.ObservationAudits.AsNoTracking().Include(a => a.Lines)
            .Where(a => a.ToolCode == tool.Code && a.Status == ObservationAuditStatus.Recorded
                && a.ObservedOn >= from && a.ObservedOn <= to)
            .ToListAsync(ct);

        var byUnitAndMonth = audits
            .GroupBy(a => (a.Unit, Month: new DateOnly(a.ObservedOn.Year, a.ObservedOn.Month, 1)))
            .OrderBy(g => g.Key.Unit, StringComparer.OrdinalIgnoreCase).ThenBy(g => g.Key.Month)
            .Select(g =>
            {
                var opportunities = g.Sum(a => a.Opportunities);
                var compliant = g.Sum(a => a.Compliant);
                return new ObservationUnitMonthDto(
                    g.Key.Unit, g.Key.Month, g.Count(), opportunities, compliant,
                    ObservationAudit.Percent(compliant, opportunities));
            })
            .ToList();

        var lines = audits.SelectMany(a => a.Lines).ToList();
        var byCriterion = tool.Criteria
            .Select(key =>
            {
                var opportunities = lines.Where(l => l.CriterionKey == key).Sum(l => l.Opportunities);
                var compliant = lines.Where(l => l.CriterionKey == key).Sum(l => l.Compliant);
                return new ObservationCriterionTotalDto(
                    key, opportunities, compliant, ObservationAudit.Percent(compliant, opportunities));
            })
            .ToList();

        var totalOpportunities = audits.Sum(a => a.Opportunities);
        var totalCompliant = audits.Sum(a => a.Compliant);
        return new ObservationComplianceDto(
            tool.Code, from, to, audits.Count, totalOpportunities, totalCompliant,
            ObservationAudit.Percent(totalCompliant, totalOpportunities), byUnitAndMonth, byCriterion);
    }
}
