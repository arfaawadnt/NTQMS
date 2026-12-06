using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NT.QAMS.Application.Abstractions;
using NT.QAMS.Application.Registers;
using NT.QAMS.Contracts.Common;
using NT.QAMS.Contracts.Registers;
using NT.QAMS.Domain.Authorization;
using NT.QAMS.WebApi.Authorization;

namespace NT.QAMS.WebApi.Controllers;

/// <summary>
/// Registers API: the small quality registers the platform ships (external
/// documents, hazardous materials, reagent lot acceptance, …), each described by
/// a definition and filled with records. One permission module governs them all.
/// </summary>
[ApiController]
[Route("api/registers")]
[Authorize]
public sealed class RegistersController(ISender sender) : ControllerBase
{
    /// <summary>Every register with this client's record counts.</summary>
    [HttpGet]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<RegisterSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await sender.Send(new GetRegistersQuery(), ct));

    /// <summary>The fields and stages a new record of this register has.</summary>
    [HttpGet("{code}")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.View)]
    [ProducesResponseType(typeof(RegisterDefinitionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDefinition(string code, CancellationToken ct) =>
        Ok(await sender.Send(new GetRegisterQuery(code), ct));

    [HttpGet("{code}/records")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.View)]
    [ProducesResponseType(typeof(PagedResponse<RegisterRecordListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Records(
        string code,
        [FromQuery] string? status,
        [FromQuery] string? search,
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = PageRequest.DefaultPageSize) =>
        Ok(await sender.Send(new GetRegisterRecordsQuery(code, status, search, page, pageSize), ct));

    /// <summary>
    /// The records a new record of this register can be raised against (instruments,
    /// QC runs that broke a rule, …), newest first, optionally narrowed by a search
    /// term or to one id.
    /// </summary>
    [HttpGet("{code}/sources")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<RegisterSourceOptionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Sources(
        string code, [FromQuery] string? search, [FromQuery] Guid? id, CancellationToken ct) =>
        Ok(await sender.Send(new GetRegisterSourcesQuery(code, search, id), ct));

    [HttpPost("{code}/records")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.Create)]
    public async Task<IActionResult> CreateRecord(string code, SaveRegisterRecordRequest request, CancellationToken ct)
    {
        var id = await sender.Send(
            new CreateRegisterRecordCommand(
                code, request.Title, request.Values, request.OwnerUserId, request.DueDate, request.SourceId), ct);
        return CreatedAtAction(nameof(RegisterRecordsController.GetById), "RegisterRecords", new { id }, new { id });
    }
}

/// <summary>One register record: read it, edit it and move it through its stages.</summary>
[ApiController]
[Route("api/register-records")]
[Authorize]
public sealed class RegisterRecordsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// The register records raised against one record of another module. For QC
    /// runs, <paramref name="parentId"/> gives the records of every run of one QC
    /// profile instead.
    /// </summary>
    [HttpGet("by-source")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.View)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkedRegisterRecordDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> BySource(
        [FromQuery] string kind, [FromQuery] Guid? sourceId, [FromQuery] Guid? parentId, CancellationToken ct) =>
        Ok(await sender.Send(new GetRegisterRecordsBySourceQuery(kind, sourceId, parentId), ct));

    [HttpGet("{id:guid}")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.View)]
    [ProducesResponseType(typeof(RegisterRecordDetailDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct) =>
        Ok(await sender.Send(new GetRegisterRecordByIdQuery(id), ct));

    [HttpPut("{id:guid}")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.Edit)]
    public async Task<IActionResult> Update(Guid id, SaveRegisterRecordRequest request, CancellationToken ct)
    {
        await sender.Send(
            new UpdateRegisterRecordCommand(id, request.Title, request.Values, request.OwnerUserId, request.DueDate), ct);
        return NoContent();
    }

    /// <summary>Moves the record to its next stage (not into the last one — that is Close).</summary>
    [HttpPost("{id:guid}/advance")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.Edit)]
    public async Task<IActionResult> Advance(Guid id, RegisterStageCommentRequest request, CancellationToken ct)
    {
        await sender.Send(new AdvanceRegisterRecordCommand(id, request.Comment), ct);
        return NoContent();
    }

    /// <summary>Returns the record to its previous stage; a comment is required.</summary>
    [HttpPost("{id:guid}/send-back")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.Edit)]
    public async Task<IActionResult> SendBack(Guid id, RegisterStageCommentRequest request, CancellationToken ct)
    {
        await sender.Send(new SendBackRegisterRecordCommand(id, request.Comment ?? string.Empty), ct);
        return NoContent();
    }

    /// <summary>Moves the record into its last stage, which closes it for good.</summary>
    [HttpPost("{id:guid}/close")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.Approve)]
    public async Task<IActionResult> Close(Guid id, RegisterStageCommentRequest request, CancellationToken ct)
    {
        await sender.Send(new CloseRegisterRecordCommand(id, request.Comment), ct);
        return NoContent();
    }

    /// <summary>Attaches a file, already uploaded through the files API, as evidence.</summary>
    [HttpPost("{id:guid}/evidence")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.Edit)]
    public async Task<IActionResult> AttachEvidence(Guid id, AttachRegisterEvidenceRequest request, CancellationToken ct)
    {
        var evidenceId = await sender.Send(new AttachRegisterEvidenceCommand(id, request.FileId), ct);
        return Ok(new { evidenceId });
    }

    [HttpDelete("{id:guid}/evidence/{evidenceId:guid}")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.Edit)]
    public async Task<IActionResult> RemoveEvidence(Guid id, Guid evidenceId, CancellationToken ct)
    {
        await sender.Send(new RemoveRegisterEvidenceCommand(id, evidenceId), ct);
        return NoContent();
    }

    /// <summary>Links the record to the nonconformance raised because of it, by the nonconformance's number.</summary>
    [HttpPut("{id:guid}/nonconformance")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.Edit)]
    public async Task<IActionResult> LinkNonconformance(Guid id, LinkRegisterRecordNcRequest request, CancellationToken ct)
    {
        await sender.Send(new LinkRegisterRecordNcCommand(id, request.NcRef), ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}/nonconformance")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.Edit)]
    public async Task<IActionResult> UnlinkNonconformance(Guid id, CancellationToken ct)
    {
        await sender.Send(new UnlinkRegisterRecordNcCommand(id), ct);
        return NoContent();
    }

    /// <summary>Withdraws an open record; the reason is kept with it.</summary>
    [HttpPost("{id:guid}/void")]
    [RequirePermission(PermissionCatalog.Registers, PermissionAction.Void)]
    public async Task<IActionResult> Void(Guid id, VoidRegisterRecordRequest request, CancellationToken ct)
    {
        await sender.Send(new VoidRegisterRecordCommand(id, request.Reason), ct);
        return NoContent();
    }
}
