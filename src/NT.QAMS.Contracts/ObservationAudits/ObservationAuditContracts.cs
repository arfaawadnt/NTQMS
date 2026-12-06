namespace NT.QAMS.Contracts.ObservationAudits;

/// <summary>A shipped observation tool and the criteria it counts.</summary>
public sealed record ObservationToolDto(string Code, IReadOnlyList<string> Criteria);

/// <summary>What was counted against one criterion.</summary>
public sealed record ObservationCountDto(string CriterionKey, int Opportunities, int Compliant);

public sealed record RecordObservationAuditRequest(
    string ToolCode, string Unit, DateOnly ObservedOn, IReadOnlyList<ObservationCountDto> Counts,
    string? Notes, Guid? DepartmentId);

public sealed record VoidObservationAuditRequest(string Reason);

public sealed record ObservationAuditListItemDto(
    Guid Id, string AuditRef, string ToolCode, string Unit, DateOnly ObservedOn,
    int Opportunities, int Compliant, decimal? CompliancePercent, string Status);

public sealed record ObservationAuditDetailDto(
    Guid Id, string AuditRef, string ToolCode, string Unit, Guid? DepartmentId, DateOnly ObservedOn,
    Guid ObserverUserId, string? ObserverName, string? Notes,
    int Opportunities, int Compliant, decimal? CompliancePercent, string Status,
    string? VoidReason, DateTimeOffset? VoidedAtUtc, IReadOnlyList<ObservationCountDto> Counts);

/// <summary>Totals of one unit in one calendar month.</summary>
/// <param name="Month">First day of the month.</param>
public sealed record ObservationUnitMonthDto(
    string Unit, DateOnly Month, int Audits, int Opportunities, int Compliant, decimal? CompliancePercent);

/// <summary>Totals of one criterion over the whole window.</summary>
public sealed record ObservationCriterionTotalDto(
    string CriterionKey, int Opportunities, int Compliant, decimal? CompliancePercent);

/// <summary>
/// Compliance of one tool over a window of whole months, voided audits left out.
/// A percentage is null where nothing was observed — never a made-up zero.
/// </summary>
public sealed record ObservationComplianceDto(
    string ToolCode, DateOnly From, DateOnly To, int Audits, int Opportunities, int Compliant,
    decimal? CompliancePercent, IReadOnlyList<ObservationUnitMonthDto> ByUnitAndMonth,
    IReadOnlyList<ObservationCriterionTotalDto> ByCriterion);
