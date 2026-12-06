using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NT.QAMS.Application.ObservationAudits;
using NT.QAMS.Contracts.ObservationAudits;
using NT.QAMS.Domain.Authorization;
using NT.QAMS.Domain.ObservationAudits;
using NT.QAMS.WebApi.Authorization;

namespace NT.QAMS.WebApi.Controllers;

/// <summary>
/// Observation audits API: hand hygiene, patient identification, infection-control
/// practice, high-alert medication and consent audits. An audit counts opportunities
/// and compliant observations per criterion in one unit; compliance is reported by
/// unit and month.
/// </summary>
[ApiController]
[Route("api/observation-audits")]
[Authorize]
public sealed class ObservationAuditsController(ISender sender) : ControllerBase
{
    [HttpGet("tools")]
    [RequirePermission(PermissionCatalog.ObservationAudits, PermissionAction.View)]
    public async Task<IActionResult> Tools(CancellationToken ct) =>
        Ok(await sender.Send(new GetObservationToolsQuery(), ct));

    [HttpGet]
    [RequirePermission(PermissionCatalog.ObservationAudits, PermissionAction.View)]
    public async Task<IActionResult> List(
        [FromQuery] string? toolCode, [FromQuery] string? unit, [FromQuery] string? status,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        Ok(await sender.Send(new GetObservationAuditsQuery(toolCode, unit, status, page, pageSize), ct));

    [HttpGet("{id:guid}")]
    [RequirePermission(PermissionCatalog.ObservationAudits, PermissionAction.View)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct) =>
        Ok(await sender.Send(new GetObservationAuditByIdQuery(id), ct));

    /// <summary>Compliance of one tool by unit and month, and by criterion.</summary>
    [HttpGet("compliance")]
    [RequirePermission(PermissionCatalog.ObservationAudits, PermissionAction.View)]
    public async Task<IActionResult> Compliance(
        [FromQuery] string toolCode, [FromQuery] int months = GetObservationComplianceQuery.DefaultMonths,
        CancellationToken ct = default) =>
        Ok(await sender.Send(new GetObservationComplianceQuery(toolCode, months), ct));

    [HttpPost]
    [RequirePermission(PermissionCatalog.ObservationAudits, PermissionAction.Create)]
    public async Task<IActionResult> Record(RecordObservationAuditRequest request, CancellationToken ct)
    {
        var counts = (request.Counts ?? [])
            .Select(c => new ObservationCount(c.CriterionKey, c.Opportunities, c.Compliant))
            .ToList();
        var id = await sender.Send(new RecordObservationAuditCommand(
            request.ToolCode, request.Unit, request.ObservedOn, counts, request.Notes, request.DepartmentId), ct);
        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpPost("{id:guid}/void")]
    [RequirePermission(PermissionCatalog.ObservationAudits, PermissionAction.Void)]
    public async Task<IActionResult> Void(Guid id, VoidObservationAuditRequest request, CancellationToken ct)
    {
        await sender.Send(new VoidObservationAuditCommand(id, request.Reason), ct);
        return NoContent();
    }
}
