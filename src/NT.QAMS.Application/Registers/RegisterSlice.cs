using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NT.QAMS.Application.Abstractions;
using NT.QAMS.Contracts.Common;
using NT.QAMS.Contracts.Registers;
using NT.QAMS.Domain.AnalyticalQuality;
using NT.QAMS.Domain.Authorization;
using NT.QAMS.Domain.Equipment;
using NT.QAMS.Domain.Registers;
using NT.QAMS.SharedKernel.Abstractions;
using NT.QAMS.SharedKernel.Primitives;

namespace NT.QAMS.Application.Registers;

// ── Shipped definitions ──────────────────────────────────────────────────────

/// <summary>Keeps the stored register definitions in step with <see cref="SystemRegisterCatalog"/>.</summary>
public static class SystemRegisters
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>
    /// Adds version 1 of each shipped register that is missing, and the next
    /// version of each whose description a release has changed. Stored versions
    /// are never altered. Returns true when the caller has something to save.
    /// </summary>
    public static async Task<bool> SeedAsync(IAppDbContext db, CancellationToken cancellationToken)
    {
        var stored = await db.RegisterDefinitions.ToListAsync(cancellationToken);
        var latest = stored
            .GroupBy(d => d.Code, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.MaxBy(d => d.Version)!, StringComparer.Ordinal);

        var changed = false;
        foreach (var register in SystemRegisterCatalog.All)
        {
            if (latest.TryGetValue(register.Code, out var current) && Same(current.Spec, register.Spec))
            {
                continue;
            }

            db.RegisterDefinitions.Add(
                RegisterDefinition.Create(register.Code, (current?.Version ?? 0) + 1, register.Spec));
            changed = true;
        }

        return changed;
    }

    private static bool Same(RegisterSpec left, RegisterSpec right) =>
        JsonSerializer.Serialize(left, Json) == JsonSerializer.Serialize(right, Json);
}

/// <summary>
/// Who may work in a confidential register. The ordinary register permissions
/// say what a user may do; this says whether a confidential register is open to
/// them at all.
/// </summary>
internal static class RegisterAccess
{
    private static readonly string ConfidentialKey =
        PermissionCatalog.Key(PermissionCatalog.ConfidentialRegisters, PermissionAction.View);

    public static bool CanSee(IUserPrivileges privileges, RegisterDefinition definition) =>
        !definition.Spec.Confidential || privileges.IsPlatformAdmin || privileges.Has(ConfidentialKey);

    public static void Ensure(IUserPrivileges privileges, RegisterDefinition definition)
    {
        if (!CanSee(privileges, definition))
        {
            throw new DomainException(
                "AUTHZ-016", "This register is confidential. Your role does not include access to confidential registers.");
        }
    }
}

/// <summary>
/// Finds register definitions and records for a caller, refusing a confidential
/// register to a caller without access, and turns definitions into the shape the
/// SPA draws.
/// </summary>
internal static class RegisterLookup
{
    /// <summary>The newest version of a register; new records are captured under it.</summary>
    public static async Task<RegisterDefinition> CurrentAsync(
        IAppDbContext db, IUserPrivileges privileges, string code, CancellationToken ct)
    {
        var definition = await db.RegisterDefinitions.AsNoTracking()
            .Where(d => d.Code == code)
            .OrderByDescending(d => d.Version)
            .FirstOrDefaultAsync(ct)
            ?? throw new DomainException("REG-404", "Register not found.");
        RegisterAccess.Ensure(privileges, definition);
        return definition;
    }

    /// <summary>The definition version a record was captured under.</summary>
    public static async Task<RegisterDefinition> OfRecordAsync(
        IAppDbContext db, IUserPrivileges privileges, RegisterRecord record, CancellationToken ct)
    {
        var definition = await db.RegisterDefinitions.AsNoTracking().SingleOrDefaultAsync(d => d.Id == record.DefinitionId, ct)
            ?? throw new DomainException("REG-404", "Register not found.");
        RegisterAccess.Ensure(privileges, definition);
        return definition;
    }

    public static async Task<RegisterRecord> RecordAsync(IAppDbContext db, Guid recordId, CancellationToken ct) =>
        await db.RegisterRecords.Include(r => r.History).Include(r => r.Evidence)
            .SingleOrDefaultAsync(r => r.Id == recordId, ct)
        ?? throw new DomainException("REG-404", "Register record not found.");

    public static RegisterTextDto Text(RegisterText text) => new(text.En, text.Ar, text.Fr);

    public static RegisterDefinitionDto ToDto(RegisterDefinition definition) => new(
        definition.Id,
        definition.Code,
        definition.Version,
        Text(definition.Spec.Name),
        definition.Spec.RefPrefix,
        definition.Spec.Frameworks,
        definition.Spec.Fields.Select(f => new RegisterFieldDto(
            f.Key,
            Text(f.Label),
            f.Type.ToString(),
            f.Required,
            (f.Choices ?? []).Select(c => new RegisterChoiceDto(c.Value, Text(c.Label))).ToArray())).ToArray(),
        definition.Spec.Stages.Select(s => new RegisterStageDto(s.Key, Text(s.Label))).ToArray(),
        definition.Spec.Confidential,
        definition.Spec.Source?.ToString());
}

/// <summary>
/// The records of other modules that register records are raised against. This is
/// the one place the register engine reads those modules: it only looks a record
/// up and words its label, and never writes to it.
/// </summary>
internal static class RegisterSources
{
    /// <summary>How many records the picker is offered at once; a search narrows the rest.</summary>
    public const int MaxOptions = 50;

    private static readonly string InControl = WestgardOutcome.InControl.ToString();

    /// <summary>
    /// The records of one kind a new register record can be raised against:
    /// instruments and reference standards still in use, QC runs that broke a
    /// rule, PT plans. Narrowed by a search term, or to one id.
    /// </summary>
    public static async Task<IReadOnlyList<RegisterSourceOptionDto>> OptionsAsync(
        IAppDbContext db, RegisterSourceKind kind, string? search, Guid? id, CancellationToken ct)
    {
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim().ToLower();
        switch (kind)
        {
            case RegisterSourceKind.Equipment:
            {
                var rows = await db.EquipmentItems.AsNoTracking()
                    .Where(e => e.Status != EquipmentStatus.Retired)
                    .Where(e => id == null || e.Id == id)
                    .Where(e => term == null || e.Code.ToLower().Contains(term) || e.Name.ToLower().Contains(term))
                    .OrderBy(e => e.Code)
                    .Take(MaxOptions)
                    .Select(e => new { e.Id, e.Code, e.Name })
                    .ToListAsync(ct);
                return rows.Select(e => new RegisterSourceOptionDto(e.Id, $"{e.Code} — {e.Name}")).ToList();
            }

            case RegisterSourceKind.ReferenceStandard:
            {
                var rows = await db.ReferenceStandards.AsNoTracking()
                    .Where(r => r.Status != ReferenceStandardStatus.Retired)
                    .Where(r => id == null || r.Id == id)
                    .Where(r => term == null || r.StandardRef.ToLower().Contains(term) || r.Name.ToLower().Contains(term))
                    .OrderBy(r => r.StandardRef)
                    .Take(MaxOptions)
                    .Select(r => new { r.Id, r.StandardRef, r.Name })
                    .ToListAsync(ct);
                return rows.Select(r => new RegisterSourceOptionDto(r.Id, $"{r.StandardRef} — {r.Name}")).ToList();
            }

            case RegisterSourceKind.PtPlan:
            {
                var rows = await db.PtPlans.AsNoTracking()
                    .Where(p => id == null || p.Id == id)
                    .Where(p => term == null || p.PlanRef.ToLower().Contains(term))
                    .OrderByDescending(p => p.Year)
                    .Take(MaxOptions)
                    .Select(p => new { p.Id, p.PlanRef, p.Year })
                    .ToListAsync(ct);
                return rows
                    .Select(p => new RegisterSourceOptionDto(p.Id, string.Create(CultureInfo.InvariantCulture, $"{p.PlanRef} ({p.Year})")))
                    .ToList();
            }

            case RegisterSourceKind.QcRun:
            {
                var rows = await (
                        from run in db.QcRuns.AsNoTracking()
                        join profile in db.QcProfiles.AsNoTracking() on run.ProfileId equals profile.Id
                        where run.Outcome != InControl
                            && (id == null || run.Id == id)
                            && (term == null || profile.Analyte.ToLower().Contains(term) || profile.Instrument.ToLower().Contains(term))
                        orderby run.MeasuredAtUtc descending
                        select new { run.Id, run.MeasuredAtUtc, run.ViolatedRules, run.Outcome, profile.Analyte, profile.Instrument })
                    .Take(MaxOptions)
                    .ToListAsync(ct);
                return rows
                    .Select(r => new RegisterSourceOptionDto(r.Id, string.Create(
                        CultureInfo.InvariantCulture,
                        $"{r.Analyte} · {r.Instrument} · {r.MeasuredAtUtc.UtcDateTime:yyyy-MM-dd HH:mm} UTC · {(r.ViolatedRules.Length > 0 ? r.ViolatedRules : r.Outcome)}")))
                    .ToList();
            }

            default:
                throw new DomainException("REG-052", "Unknown kind of source record.");
        }
    }

    /// <summary>
    /// Read-guard for a new record: the source the caller chose must be one the
    /// register accepts and must exist for this client. Returns it with its label,
    /// or null for a register without a source.
    /// </summary>
    public static async Task<RegisterSourceLink?> LinkAsync(
        IAppDbContext db, RegisterDefinition definition, Guid? sourceId, CancellationToken ct)
    {
        if (definition.Spec.Source is not { } kind)
        {
            return sourceId is null
                ? null
                : throw new DomainException("REG-050", "This register's records are not raised against another record.");
        }

        if (sourceId is not { } id || id == Guid.Empty)
        {
            throw new DomainException("REG-049", "Choose the record this one is raised against.");
        }

        var found = (await OptionsAsync(db, kind, search: null, id, ct)).SingleOrDefault()
            ?? throw new DomainException("REG-051", "The chosen record was not found, or records can no longer be raised against it.");
        return new RegisterSourceLink(found.Id, found.Label);
    }

    public static RegisterSourceKind Parse(string? kind) =>
        Enum.TryParse<RegisterSourceKind>(kind, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw new DomainException("REG-052", "Unknown kind of source record.");
}

// ── Queries ──────────────────────────────────────────────────────────────────

/// <summary>Every register, newest version, with this client's record counts.</summary>
public sealed record GetRegistersQuery : IQuery<IReadOnlyList<RegisterSummaryDto>>;

public sealed class GetRegistersHandler(IAppDbContext db, IUserPrivileges privileges)
    : IQueryHandler<GetRegistersQuery, IReadOnlyList<RegisterSummaryDto>>
{
    public async Task<IReadOnlyList<RegisterSummaryDto>> Handle(GetRegistersQuery q, CancellationToken ct)
    {
        var definitions = await db.RegisterDefinitions.AsNoTracking().ToListAsync(ct);
        var counts = await db.RegisterRecords.AsNoTracking()
            .GroupBy(r => new { r.RegisterCode, r.Status })
            .Select(g => new { g.Key.RegisterCode, g.Key.Status, Count = g.Count() })
            .ToListAsync(ct);

        return definitions
            .GroupBy(d => d.Code, StringComparer.Ordinal)
            .Select(g => g.MaxBy(d => d.Version)!)
            .Where(d => RegisterAccess.CanSee(privileges, d))
            .OrderBy(d => d.Spec.Name.En, StringComparer.Ordinal)
            .Select(d => new RegisterSummaryDto(
                d.Code,
                RegisterLookup.Text(d.Spec.Name),
                d.Spec.RefPrefix,
                d.Spec.Frameworks,
                counts.Where(c => c.RegisterCode == d.Code && c.Status == RegisterRecordStatus.Open).Sum(c => c.Count),
                counts.Where(c => c.RegisterCode == d.Code).Sum(c => c.Count),
                d.Spec.Confidential))
            .ToList();
    }
}

/// <summary>The newest version of one register: what a new record of it holds.</summary>
public sealed record GetRegisterQuery(string Code) : IQuery<RegisterDefinitionDto>;

public sealed class GetRegisterHandler(IAppDbContext db, IUserPrivileges privileges)
    : IQueryHandler<GetRegisterQuery, RegisterDefinitionDto>
{
    public async Task<RegisterDefinitionDto> Handle(GetRegisterQuery q, CancellationToken ct) =>
        RegisterLookup.ToDto(await RegisterLookup.CurrentAsync(db, privileges, q.Code, ct));
}

public sealed record GetRegisterRecordsQuery(
    string Code,
    string? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = PageRequest.DefaultPageSize) : IQuery<PagedResponse<RegisterRecordListItemDto>>;

public sealed class GetRegisterRecordsHandler(IAppDbContext db, IUserPrivileges privileges)
    : IQueryHandler<GetRegisterRecordsQuery, PagedResponse<RegisterRecordListItemDto>>
{
    public async Task<PagedResponse<RegisterRecordListItemDto>> Handle(GetRegisterRecordsQuery q, CancellationToken ct)
    {
        await RegisterLookup.CurrentAsync(db, privileges, q.Code, ct);

        var query = db.RegisterRecords.AsNoTracking().Where(r => r.RegisterCode == q.Code);
        if (Enum.TryParse<RegisterRecordStatus>(q.Status, ignoreCase: true, out var status))
        {
            query = query.Where(r => r.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim().ToLower();
            query = query.Where(r => r.Title.ToLower().Contains(term) || r.RecordRef.ToLower().Contains(term));
        }

        var page = await query
            .OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new
            {
                r.Id, r.RecordRef, r.Title, r.StageKey, r.Status, r.OwnerUserId, r.DueDate, r.CreatedAtUtc, r.DefinitionId,
            })
            .ToPagedAsync(PageRequest.Normalized(q.Page, q.PageSize), ct);

        // A record names its stage as its own definition version does, which may be older than the current one.
        var definitionIds = page.Items.Select(r => r.DefinitionId).Distinct().ToList();
        var definitions = await db.RegisterDefinitions.AsNoTracking()
            .Where(d => definitionIds.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, ct);

        var items = page.Items
            .Select(r =>
            {
                var stage = definitions.TryGetValue(r.DefinitionId, out var definition)
                    ? definition.Spec.Stages.FirstOrDefault(s => s.Key == r.StageKey)
                    : null;
                return new RegisterRecordListItemDto(
                    r.Id, r.RecordRef, r.Title, r.StageKey,
                    stage is null ? null : RegisterLookup.Text(stage.Label),
                    r.Status.ToString(), r.OwnerUserId, r.DueDate, r.CreatedAtUtc);
            })
            .ToList();

        return new PagedResponse<RegisterRecordListItemDto>(items, page.Total, page.Page, page.PageSize);
    }
}

public sealed record GetRegisterRecordByIdQuery(Guid RecordId) : IQuery<RegisterRecordDetailDto>;

public sealed class GetRegisterRecordByIdHandler(IAppDbContext db, IUserPrivileges privileges)
    : IQueryHandler<GetRegisterRecordByIdQuery, RegisterRecordDetailDto>
{
    public async Task<RegisterRecordDetailDto> Handle(GetRegisterRecordByIdQuery q, CancellationToken ct)
    {
        var record = await db.RegisterRecords.AsNoTracking().Include(r => r.History).Include(r => r.Evidence)
            .SingleOrDefaultAsync(r => r.Id == q.RecordId, ct)
            ?? throw new DomainException("REG-404", "Register record not found.");
        var definition = await RegisterLookup.OfRecordAsync(db, privileges, record, ct);

        return new RegisterRecordDetailDto(
            record.Id, record.RecordRef, record.Title, record.Values, record.StageKey, record.Status.ToString(),
            record.OwnerUserId, record.DueDate, record.VoidReason, record.CreatedAtUtc, record.CreatedBy,
            RegisterLookup.ToDto(definition),
            record.History
                .OrderBy(h => h.AtUtc)
                .Select(h => new RegisterStageChangeDto(h.FromStage, h.ToStage, h.ByUserId, h.AtUtc, h.Comment))
                .ToList(),
            record.Evidence
                .OrderBy(e => e.AddedAtUtc)
                .Select(e => new RegisterEvidenceDto(e.Id, e.FileId, e.FileName, e.AddedByUserId, e.AddedAtUtc))
                .ToList(),
            record.LinkedNcId,
            record.LinkedNcRef,
            record.SourceKind?.ToString(),
            record.SourceId,
            record.SourceRef);
    }
}

/// <summary>What a new record of a register can be raised against; empty for a register without a source.</summary>
public sealed record GetRegisterSourcesQuery(string Code, string? Search = null, Guid? Id = null)
    : IQuery<IReadOnlyList<RegisterSourceOptionDto>>;

public sealed class GetRegisterSourcesHandler(IAppDbContext db, IUserPrivileges privileges)
    : IQueryHandler<GetRegisterSourcesQuery, IReadOnlyList<RegisterSourceOptionDto>>
{
    public async Task<IReadOnlyList<RegisterSourceOptionDto>> Handle(GetRegisterSourcesQuery q, CancellationToken ct)
    {
        var definition = await RegisterLookup.CurrentAsync(db, privileges, q.Code, ct);
        return definition.Spec.Source is { } kind
            ? await RegisterSources.OptionsAsync(db, kind, q.Search, q.Id, ct)
            : [];
    }
}

/// <summary>
/// The register records raised against one record of another module, newest
/// first — what that record's own page lists. With <paramref name="ParentId"/>
/// instead of <paramref name="SourceId"/>, the records of every QC run of one QC
/// profile.
/// </summary>
public sealed record GetRegisterRecordsBySourceQuery(string Kind, Guid? SourceId, Guid? ParentId = null)
    : IQuery<IReadOnlyList<LinkedRegisterRecordDto>>;

public sealed class GetRegisterRecordsBySourceHandler(IAppDbContext db, IUserPrivileges privileges)
    : IQueryHandler<GetRegisterRecordsBySourceQuery, IReadOnlyList<LinkedRegisterRecordDto>>
{
    /// <summary>The most records one source page lists.</summary>
    public const int MaxRecords = 200;

    public async Task<IReadOnlyList<LinkedRegisterRecordDto>> Handle(GetRegisterRecordsBySourceQuery q, CancellationToken ct)
    {
        var kind = RegisterSources.Parse(q.Kind);
        if ((q.SourceId is null) == (q.ParentId is null) || (q.ParentId is not null && kind != RegisterSourceKind.QcRun))
        {
            throw new DomainException(
                "REG-053", "Name the source record, or — for QC runs only — the QC profile whose runs are meant.");
        }

        var query = db.RegisterRecords.AsNoTracking().Where(r => r.SourceKind == kind);
        query = q.SourceId is { } sourceId
            ? query.Where(r => r.SourceId == sourceId)
            : query.Where(r => db.QcRuns.Where(run => run.ProfileId == q.ParentId).Select(run => (Guid?)run.Id).Contains(r.SourceId));

        var records = await query
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(MaxRecords)
            .Select(r => new
            {
                r.Id, r.RegisterCode, r.RecordRef, r.Title, r.StageKey, r.Status, r.SourceId, r.SourceRef, r.CreatedAtUtc, r.DefinitionId,
            })
            .ToListAsync(ct);

        var definitionIds = records.Select(r => r.DefinitionId).Distinct().ToList();
        var definitions = await db.RegisterDefinitions.AsNoTracking()
            .Where(d => definitionIds.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, ct);

        return records
            .Where(r => definitions.TryGetValue(r.DefinitionId, out var definition) && RegisterAccess.CanSee(privileges, definition))
            .Select(r =>
            {
                var definition = definitions[r.DefinitionId];
                var stage = definition.Spec.Stages.FirstOrDefault(s => s.Key == r.StageKey);
                return new LinkedRegisterRecordDto(
                    r.Id, r.RegisterCode, RegisterLookup.Text(definition.Spec.Name), r.RecordRef, r.Title,
                    stage is null ? null : RegisterLookup.Text(stage.Label),
                    r.Status.ToString(), r.SourceId!.Value, r.SourceRef ?? string.Empty, r.CreatedAtUtc);
            })
            .ToList();
    }
}

// ── Commands ─────────────────────────────────────────────────────────────────

[RequirePermissionPolicy(PermissionCatalog.Registers, PermissionAction.Create)]
public sealed record CreateRegisterRecordCommand(
    string Code,
    string Title,
    IReadOnlyDictionary<string, string?>? Values,
    Guid? OwnerUserId,
    DateOnly? DueDate,
    Guid? SourceId = null) : ICommand<Guid>;

public sealed class CreateRegisterRecordValidator : AbstractValidator<CreateRegisterRecordCommand>
{
    public CreateRegisterRecordValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(RegisterDefinition.MaxCodeLength);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(RegisterRecord.MaxTitleLength);
        RuleForEach(x => x.Values).Must(v => v.Value is null || v.Value.Length <= RegisterDefinition.MaxLongTextLength)
            .WithMessage($"A field value must not exceed {RegisterDefinition.MaxLongTextLength} characters.");
    }
}

public sealed class CreateRegisterRecordHandler(
    IAppDbContext db, IUserPrivileges privileges, ICurrentTenant tenant, IReferenceNumberGenerator refs)
    : ICommandHandler<CreateRegisterRecordCommand, Guid>
{
    public async Task<Guid> Handle(CreateRegisterRecordCommand c, CancellationToken ct)
    {
        var tenantId = tenant.TenantId ?? throw new DomainException("TEN-001", "Tenant context is required.");
        var definition = await RegisterLookup.CurrentAsync(db, privileges, c.Code, ct);

        // Check the content before a number is drawn, so a refused record leaves no gap in the sequence.
        definition.Normalize(c.Values);
        var source = await RegisterSources.LinkAsync(db, definition, c.SourceId, ct);

        var recordRef = await refs.NextAsync(tenantId, definition.Spec.RefPrefix, ct);
        var record = RegisterRecord.Create(definition, recordRef, c.Title, c.Values, c.OwnerUserId, c.DueDate, source);
        db.RegisterRecords.Add(record);
        await db.SaveChangesAsync(ct);
        return record.Id;
    }
}

[RequirePermissionPolicy(PermissionCatalog.Registers, PermissionAction.Edit)]
public sealed record UpdateRegisterRecordCommand(
    Guid RecordId,
    string Title,
    IReadOnlyDictionary<string, string?>? Values,
    Guid? OwnerUserId,
    DateOnly? DueDate) : ICommand;

public sealed class UpdateRegisterRecordValidator : AbstractValidator<UpdateRegisterRecordCommand>
{
    public UpdateRegisterRecordValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(RegisterRecord.MaxTitleLength);
        RuleForEach(x => x.Values).Must(v => v.Value is null || v.Value.Length <= RegisterDefinition.MaxLongTextLength)
            .WithMessage($"A field value must not exceed {RegisterDefinition.MaxLongTextLength} characters.");
    }
}

public sealed class UpdateRegisterRecordHandler(IAppDbContext db, IUserPrivileges privileges)
    : ICommandHandler<UpdateRegisterRecordCommand>
{
    public async Task Handle(UpdateRegisterRecordCommand c, CancellationToken ct)
    {
        var record = await RegisterLookup.RecordAsync(db, c.RecordId, ct);
        var definition = await RegisterLookup.OfRecordAsync(db, privileges, record, ct);
        record.Update(definition, c.Title, c.Values, c.OwnerUserId, c.DueDate);
        await db.SaveChangesAsync(ct);
    }
}

[RequirePermissionPolicy(PermissionCatalog.Registers, PermissionAction.Edit)]
public sealed record AdvanceRegisterRecordCommand(Guid RecordId, string? Comment) : ICommand;

public sealed class AdvanceRegisterRecordValidator : AbstractValidator<AdvanceRegisterRecordCommand>
{
    public AdvanceRegisterRecordValidator() => RuleFor(x => x.Comment).MaximumLength(RegisterRecord.MaxCommentLength);
}

public sealed class AdvanceRegisterRecordHandler(IAppDbContext db, IUserPrivileges privileges, ICurrentUser user, IClock clock)
    : ICommandHandler<AdvanceRegisterRecordCommand>
{
    public async Task Handle(AdvanceRegisterRecordCommand c, CancellationToken ct)
    {
        var record = await RegisterLookup.RecordAsync(db, c.RecordId, ct);
        var definition = await RegisterLookup.OfRecordAsync(db, privileges, record, ct);
        record.Advance(definition, user.UserId ?? Guid.Empty, clock.UtcNow, c.Comment);
        await db.SaveChangesAsync(ct);
    }
}

[RequirePermissionPolicy(PermissionCatalog.Registers, PermissionAction.Edit)]
public sealed record SendBackRegisterRecordCommand(Guid RecordId, string Comment) : ICommand;

public sealed class SendBackRegisterRecordValidator : AbstractValidator<SendBackRegisterRecordCommand>
{
    public SendBackRegisterRecordValidator() =>
        RuleFor(x => x.Comment).NotEmpty().MaximumLength(RegisterRecord.MaxCommentLength);
}

public sealed class SendBackRegisterRecordHandler(IAppDbContext db, IUserPrivileges privileges, ICurrentUser user, IClock clock)
    : ICommandHandler<SendBackRegisterRecordCommand>
{
    public async Task Handle(SendBackRegisterRecordCommand c, CancellationToken ct)
    {
        var record = await RegisterLookup.RecordAsync(db, c.RecordId, ct);
        var definition = await RegisterLookup.OfRecordAsync(db, privileges, record, ct);
        record.SendBack(definition, user.UserId ?? Guid.Empty, clock.UtcNow, c.Comment);
        await db.SaveChangesAsync(ct);
    }
}

/// <summary>Closing is the approval of a record, so it is its own privilege.</summary>
[RequirePermissionPolicy(PermissionCatalog.Registers, PermissionAction.Approve)]
public sealed record CloseRegisterRecordCommand(Guid RecordId, string? Comment) : ICommand;

public sealed class CloseRegisterRecordValidator : AbstractValidator<CloseRegisterRecordCommand>
{
    public CloseRegisterRecordValidator() => RuleFor(x => x.Comment).MaximumLength(RegisterRecord.MaxCommentLength);
}

public sealed class CloseRegisterRecordHandler(IAppDbContext db, IUserPrivileges privileges, ICurrentUser user, IClock clock)
    : ICommandHandler<CloseRegisterRecordCommand>
{
    public async Task Handle(CloseRegisterRecordCommand c, CancellationToken ct)
    {
        var record = await RegisterLookup.RecordAsync(db, c.RecordId, ct);
        var definition = await RegisterLookup.OfRecordAsync(db, privileges, record, ct);
        record.Close(definition, user.UserId ?? Guid.Empty, clock.UtcNow, c.Comment);
        await db.SaveChangesAsync(ct);
    }
}

[RequirePermissionPolicy(PermissionCatalog.Registers, PermissionAction.Void)]
public sealed record VoidRegisterRecordCommand(Guid RecordId, string Reason) : ICommand;

public sealed class VoidRegisterRecordValidator : AbstractValidator<VoidRegisterRecordCommand>
{
    public VoidRegisterRecordValidator() =>
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(RegisterRecord.MaxCommentLength);
}

public sealed class VoidRegisterRecordHandler(IAppDbContext db, IUserPrivileges privileges)
    : ICommandHandler<VoidRegisterRecordCommand>
{
    public async Task Handle(VoidRegisterRecordCommand c, CancellationToken ct)
    {
        var record = await RegisterLookup.RecordAsync(db, c.RecordId, ct);
        await RegisterLookup.OfRecordAsync(db, privileges, record, ct);
        record.Void(c.Reason);
        await db.SaveChangesAsync(ct);
    }
}

// ── Evidence and the link to a nonconformance ────────────────────────────────

[RequirePermissionPolicy(PermissionCatalog.Registers, PermissionAction.Edit)]
public sealed record AttachRegisterEvidenceCommand(Guid RecordId, Guid FileId) : ICommand<Guid>;

public sealed class AttachRegisterEvidenceValidator : AbstractValidator<AttachRegisterEvidenceCommand>
{
    public AttachRegisterEvidenceValidator() => RuleFor(x => x.FileId).NotEmpty();
}

public sealed class AttachRegisterEvidenceHandler(
    IAppDbContext db, IUserPrivileges privileges, ICurrentUser user, IClock clock)
    : ICommandHandler<AttachRegisterEvidenceCommand, Guid>
{
    public async Task<Guid> Handle(AttachRegisterEvidenceCommand c, CancellationToken ct)
    {
        var record = await RegisterLookup.RecordAsync(db, c.RecordId, ct);
        await RegisterLookup.OfRecordAsync(db, privileges, record, ct);

        // Read-guard: the file must be one this client has stored; its own name is what is recorded.
        var fileName = await db.Files.AsNoTracking()
            .Where(f => f.Id == c.FileId).Select(f => f.FileName).SingleOrDefaultAsync(ct)
            ?? throw new DomainException("REG-404", "Evidence file not found.");

        var id = record.AttachEvidence(c.FileId, fileName, user.UserId ?? Guid.Empty, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return id;
    }
}

[RequirePermissionPolicy(PermissionCatalog.Registers, PermissionAction.Edit)]
public sealed record RemoveRegisterEvidenceCommand(Guid RecordId, Guid EvidenceId) : ICommand;

public sealed class RemoveRegisterEvidenceHandler(IAppDbContext db, IUserPrivileges privileges)
    : ICommandHandler<RemoveRegisterEvidenceCommand>
{
    public async Task Handle(RemoveRegisterEvidenceCommand c, CancellationToken ct)
    {
        var record = await RegisterLookup.RecordAsync(db, c.RecordId, ct);
        await RegisterLookup.OfRecordAsync(db, privileges, record, ct);
        record.RemoveEvidence(c.EvidenceId);
        await db.SaveChangesAsync(ct);
    }
}

[RequirePermissionPolicy(PermissionCatalog.Registers, PermissionAction.Edit)]
public sealed record LinkRegisterRecordNcCommand(Guid RecordId, string NcRef) : ICommand;

public sealed class LinkRegisterRecordNcValidator : AbstractValidator<LinkRegisterRecordNcCommand>
{
    public LinkRegisterRecordNcValidator() => RuleFor(x => x.NcRef).NotEmpty().MaximumLength(RegisterRecord.MaxRefLength);
}

public sealed class LinkRegisterRecordNcHandler(IAppDbContext db, IUserPrivileges privileges)
    : ICommandHandler<LinkRegisterRecordNcCommand>
{
    public async Task Handle(LinkRegisterRecordNcCommand c, CancellationToken ct)
    {
        var record = await RegisterLookup.RecordAsync(db, c.RecordId, ct);
        await RegisterLookup.OfRecordAsync(db, privileges, record, ct);

        // Read-guard: the nonconformance must exist for this client; it is found by the number users know it by.
        var wanted = c.NcRef.Trim().ToUpper();
        var nc = await db.Nonconformances.AsNoTracking()
            .Where(n => n.NcRef.ToUpper() == wanted).Select(n => new { n.Id, n.NcRef }).SingleOrDefaultAsync(ct)
            ?? throw new DomainException("REG-048", $"No nonconformance has the number '{c.NcRef.Trim()}'.");

        record.LinkNonconformance(nc.Id, nc.NcRef);
        await db.SaveChangesAsync(ct);
    }
}

[RequirePermissionPolicy(PermissionCatalog.Registers, PermissionAction.Edit)]
public sealed record UnlinkRegisterRecordNcCommand(Guid RecordId) : ICommand;

public sealed class UnlinkRegisterRecordNcHandler(IAppDbContext db, IUserPrivileges privileges)
    : ICommandHandler<UnlinkRegisterRecordNcCommand>
{
    public async Task Handle(UnlinkRegisterRecordNcCommand c, CancellationToken ct)
    {
        var record = await RegisterLookup.RecordAsync(db, c.RecordId, ct);
        await RegisterLookup.OfRecordAsync(db, privileges, record, ct);
        record.UnlinkNonconformance();
        await db.SaveChangesAsync(ct);
    }
}
