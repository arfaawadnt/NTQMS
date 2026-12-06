using NT.QAMS.SharedKernel.MultiTenancy;
using NT.QAMS.SharedKernel.Primitives;

namespace NT.QAMS.Domain.ObservationAudits;

/// <summary>Lifecycle of an observation audit.</summary>
public enum ObservationAuditStatus
{
    /// <summary>Counted in the compliance figures.</summary>
    Recorded,

    /// <summary>Withdrawn with a reason; kept for the trail and left out of every figure.</summary>
    Voided,
}

/// <summary>What the observer counted against one criterion.</summary>
/// <param name="CriterionKey">Key of the criterion in the tool.</param>
/// <param name="Opportunities">Times the criterion applied while observing.</param>
/// <param name="Compliant">Times it was met.</param>
public sealed record ObservationCount(string CriterionKey, int Opportunities, int Compliant);

/// <summary>The stored count of one criterion of an audit.</summary>
public sealed class ObservationLine : Entity
{
    internal ObservationLine(string criterionKey, int opportunities, int compliant)
    {
        CriterionKey = criterionKey;
        Opportunities = opportunities;
        Compliant = compliant;
    }

    private ObservationLine()
    {
        CriterionKey = null!;
    }

    public string CriterionKey { get; private set; }
    public int Opportunities { get; private set; }
    public int Compliant { get; private set; }
}

/// <summary>
/// One observation session with one tool in one unit: hand hygiene, patient
/// identification, infection-control practice, high-alert medication storage or
/// consent. The observer counts, per criterion, how often it applied and how often
/// it was met; compliance is compliant ÷ opportunities. Only counts are kept — no
/// patient and no observed member of staff is identified.
/// <para>
/// A recorded audit is not edited: a wrong one is voided with a reason and entered
/// again, so the figures quoted for a month can always be rebuilt from the trail.
/// </para>
/// </summary>
public sealed class ObservationAudit : AggregateRoot, ITenantScoped, IAllocatable
{
    public const int MaxRefLength = 30;
    public const int MaxUnitLength = 100;
    public const int MaxNotesLength = 2000;
    public const int MaxReasonLength = 1000;
    public const int MaxCountPerCriterion = 100_000;

    private readonly List<ObservationLine> _lines = [];

    private ObservationAudit()
    {
        AuditRef = null!;
        ToolCode = null!;
        Unit = null!;
    }

    /// <inheritdoc />
    public Guid TenantId { get; set; }

    /// <inheritdoc />
    public Guid? BranchId { get; set; }

    /// <inheritdoc />
    public Guid? DepartmentId { get; set; }

    /// <summary>Human-readable number, e.g. <c>OBS-2026-0001</c>.</summary>
    public string AuditRef { get; private set; }

    /// <summary>Code of the tool in <see cref="ObservationToolCatalog"/>.</summary>
    public string ToolCode { get; private set; }

    /// <summary>The ward or unit observed; compliance is reported by this name.</summary>
    public string Unit { get; private set; }

    public DateOnly ObservedOn { get; private set; }
    public Guid ObserverUserId { get; private set; }
    public string? Notes { get; private set; }

    /// <summary>Sum of the lines' opportunities, stored so periods can be totalled in the database.</summary>
    public int Opportunities { get; private set; }

    /// <summary>Sum of the lines' compliant counts.</summary>
    public int Compliant { get; private set; }

    public ObservationAuditStatus Status { get; private set; }
    public string? VoidReason { get; private set; }
    public Guid? VoidedBy { get; private set; }
    public DateTimeOffset? VoidedAtUtc { get; private set; }

    public IReadOnlyList<ObservationLine> Lines => _lines.AsReadOnly();

    /// <summary>Compliance of this audit in percent, to one decimal place.</summary>
    public decimal CompliancePercent => Percent(Compliant, Opportunities)!.Value;

    /// <summary>
    /// Compliant ÷ opportunities in percent to one decimal place, or null when nothing was
    /// observed. A half rounds away from zero, as the database's own ROUND does, so a figure
    /// reads the same whether the application or a query computed it.
    /// </summary>
    public static decimal? Percent(int compliant, int opportunities) =>
        opportunities == 0 ? null : decimal.Round(compliant * 100m / opportunities, 1, MidpointRounding.AwayFromZero);

    /// <summary>Records an audit. Criteria with no opportunity are left out.</summary>
    public static ObservationAudit Record(
        string auditRef, ObservationTool tool, string unit, DateOnly observedOn, DateOnly latestDate,
        Guid observerUserId, IReadOnlyList<ObservationCount> counts, string? notes, Guid? departmentId = null)
    {
        ArgumentNullException.ThrowIfNull(tool);

        if (string.IsNullOrWhiteSpace(unit))
        {
            throw new DomainException("OBS-001", "The unit observed is required.");
        }

        if (observedOn > latestDate)
        {
            throw new DomainException("OBS-002", "An observation cannot be dated in the future.");
        }

        var audit = new ObservationAudit
        {
            AuditRef = auditRef,
            ToolCode = tool.Code,
            Unit = unit.Trim(),
            ObservedOn = observedOn,
            ObserverUserId = observerUserId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            DepartmentId = departmentId,
            Status = ObservationAuditStatus.Recorded,
        };

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var count in counts ?? [])
        {
            if (!tool.Criteria.Contains(count.CriterionKey, StringComparer.Ordinal) || !seen.Add(count.CriterionKey))
            {
                throw new DomainException("OBS-003", $"'{count.CriterionKey}' is not a criterion of this tool, or is given twice.");
            }

            if (count.Opportunities is < 0 or > MaxCountPerCriterion
                || count.Compliant < 0 || count.Compliant > count.Opportunities)
            {
                throw new DomainException(
                    "OBS-004", "Compliant must be between zero and the number of opportunities.");
            }

            if (count.Opportunities > 0)
            {
                audit._lines.Add(new ObservationLine(count.CriterionKey, count.Opportunities, count.Compliant));
            }
        }

        if (audit._lines.Count == 0)
        {
            throw new DomainException("OBS-005", "Record at least one opportunity.");
        }

        audit.Opportunities = audit._lines.Sum(l => l.Opportunities);
        audit.Compliant = audit._lines.Sum(l => l.Compliant);
        return audit;
    }

    /// <summary>Withdraws the audit from the figures, with the reason.</summary>
    public void Void(Guid byUserId, string reason, DateTimeOffset at)
    {
        if (Status == ObservationAuditStatus.Voided)
        {
            throw new InvalidStateTransitionException("OBS-011", "This audit is already voided.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException("OBS-010", "A reason is required to void an audit.");
        }

        Status = ObservationAuditStatus.Voided;
        VoidReason = reason.Trim();
        VoidedBy = byUserId;
        VoidedAtUtc = at;
    }
}
