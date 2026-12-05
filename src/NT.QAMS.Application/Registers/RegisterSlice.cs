using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NT.QAMS.Application.Abstractions;
using NT.QAMS.Contracts.Common;
using NT.QAMS.Contracts.Registers;
using NT.QAMS.Domain.Authorization;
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

/// <summary>Finds register definitions and turns them into the shape the SPA draws.</summary>
internal static class RegisterLookup
{
    /// <summary>The newest version of a register; new records are captured under it.</summary>
    public static async Task<RegisterDefinition> CurrentAsync(IAppDbContext db, string code, CancellationToken ct) =>
        await db.RegisterDefinitions.AsNoTracking()
            .Where(d => d.Code == code)
            .OrderByDescending(d => d.Version)
            .FirstOrDefaultAsync(ct)
        ?? throw new DomainException("REG-404", "Register not found.");

    /// <summary>The definition version a record was captured under.</summary>
    public static async Task<RegisterDefinition> OfRecordAsync(IAppDbContext db, RegisterRecord record, CancellationToken ct) =>
        await db.RegisterDefinitions.AsNoTracking().SingleOrDefaultAsync(d => d.Id == record.DefinitionId, ct)
        ?? throw new DomainException("REG-404", "Register not found.");

    public static async Task<RegisterRecord> RecordAsync(IAppDbContext db, Guid recordId, CancellationToken ct) =>
        await db.RegisterRecords.Include(r => r.History).SingleOrDefaultAsync(r => r.Id == recordId, ct)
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
        definition.Spec.Stages.Select(s => new RegisterStageDto(s.Key, Text(s.Label))).ToArray());
}

// ── Queries ──────────────────────────────────────────────────────────────────

/// <summary>Every register, newest version, with this client's record counts.</summary>
public sealed record GetRegistersQuery : IQuery<IReadOnlyList<RegisterSummaryDto>>;

public sealed class GetRegistersHandler(IAppDbContext db)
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
            .OrderBy(d => d.Spec.Name.En, StringComparer.Ordinal)
            .Select(d => new RegisterSummaryDto(
                d.Code,
                RegisterLookup.Text(d.Spec.Name),
                d.Spec.RefPrefix,
                d.Spec.Frameworks,
                counts.Where(c => c.RegisterCode == d.Code && c.Status == RegisterRecordStatus.Open).Sum(c => c.Count),
                counts.Where(c => c.RegisterCode == d.Code).Sum(c => c.Count)))
            .ToList();
    }
}

/// <summary>The newest version of one register: what a new record of it holds.</summary>
public sealed record GetRegisterQuery(string Code) : IQuery<RegisterDefinitionDto>;

public sealed class GetRegisterHandler(IAppDbContext db) : IQueryHandler<GetRegisterQuery, RegisterDefinitionDto>
{
    public async Task<RegisterDefinitionDto> Handle(GetRegisterQuery q, CancellationToken ct) =>
        RegisterLookup.ToDto(await RegisterLookup.CurrentAsync(db, q.Code, ct));
}

public sealed record GetRegisterRecordsQuery(
    string Code,
    string? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = PageRequest.DefaultPageSize) : IQuery<PagedResponse<RegisterRecordListItemDto>>;

public sealed class GetRegisterRecordsHandler(IAppDbContext db)
    : IQueryHandler<GetRegisterRecordsQuery, PagedResponse<RegisterRecordListItemDto>>
{
    public async Task<PagedResponse<RegisterRecordListItemDto>> Handle(GetRegisterRecordsQuery q, CancellationToken ct)
    {
        await RegisterLookup.CurrentAsync(db, q.Code, ct);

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

public sealed class GetRegisterRecordByIdHandler(IAppDbContext db)
    : IQueryHandler<GetRegisterRecordByIdQuery, RegisterRecordDetailDto>
{
    public async Task<RegisterRecordDetailDto> Handle(GetRegisterRecordByIdQuery q, CancellationToken ct)
    {
        var record = await db.RegisterRecords.AsNoTracking().Include(r => r.History)
            .SingleOrDefaultAsync(r => r.Id == q.RecordId, ct)
            ?? throw new DomainException("REG-404", "Register record not found.");
        var definition = await RegisterLookup.OfRecordAsync(db, record, ct);

        return new RegisterRecordDetailDto(
            record.Id, record.RecordRef, record.Title, record.Values, record.StageKey, record.Status.ToString(),
            record.OwnerUserId, record.DueDate, record.VoidReason, record.CreatedAtUtc, record.CreatedBy,
            RegisterLookup.ToDto(definition),
            record.History
                .OrderBy(h => h.AtUtc)
                .Select(h => new RegisterStageChangeDto(h.FromStage, h.ToStage, h.ByUserId, h.AtUtc, h.Comment))
                .ToList());
    }
}

// ── Commands ─────────────────────────────────────────────────────────────────

[RequirePermissionPolicy(PermissionCatalog.Registers, PermissionAction.Create)]
public sealed record CreateRegisterRecordCommand(
    string Code,
    string Title,
    IReadOnlyDictionary<string, string?>? Values,
    Guid? OwnerUserId,
    DateOnly? DueDate) : ICommand<Guid>;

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

public sealed class CreateRegisterRecordHandler(IAppDbContext db, ICurrentTenant tenant, IReferenceNumberGenerator refs)
    : ICommandHandler<CreateRegisterRecordCommand, Guid>
{
    public async Task<Guid> Handle(CreateRegisterRecordCommand c, CancellationToken ct)
    {
        var tenantId = tenant.TenantId ?? throw new DomainException("TEN-001", "Tenant context is required.");
        var definition = await RegisterLookup.CurrentAsync(db, c.Code, ct);

        // Check the content before a number is drawn, so a refused record leaves no gap in the sequence.
        definition.Normalize(c.Values);

        var recordRef = await refs.NextAsync(tenantId, definition.Spec.RefPrefix, ct);
        var record = RegisterRecord.Create(definition, recordRef, c.Title, c.Values, c.OwnerUserId, c.DueDate);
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

public sealed class UpdateRegisterRecordHandler(IAppDbContext db) : ICommandHandler<UpdateRegisterRecordCommand>
{
    public async Task Handle(UpdateRegisterRecordCommand c, CancellationToken ct)
    {
        var record = await RegisterLookup.RecordAsync(db, c.RecordId, ct);
        var definition = await RegisterLookup.OfRecordAsync(db, record, ct);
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

public sealed class AdvanceRegisterRecordHandler(IAppDbContext db, ICurrentUser user, IClock clock)
    : ICommandHandler<AdvanceRegisterRecordCommand>
{
    public async Task Handle(AdvanceRegisterRecordCommand c, CancellationToken ct)
    {
        var record = await RegisterLookup.RecordAsync(db, c.RecordId, ct);
        var definition = await RegisterLookup.OfRecordAsync(db, record, ct);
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

public sealed class SendBackRegisterRecordHandler(IAppDbContext db, ICurrentUser user, IClock clock)
    : ICommandHandler<SendBackRegisterRecordCommand>
{
    public async Task Handle(SendBackRegisterRecordCommand c, CancellationToken ct)
    {
        var record = await RegisterLookup.RecordAsync(db, c.RecordId, ct);
        var definition = await RegisterLookup.OfRecordAsync(db, record, ct);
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

public sealed class CloseRegisterRecordHandler(IAppDbContext db, ICurrentUser user, IClock clock)
    : ICommandHandler<CloseRegisterRecordCommand>
{
    public async Task Handle(CloseRegisterRecordCommand c, CancellationToken ct)
    {
        var record = await RegisterLookup.RecordAsync(db, c.RecordId, ct);
        var definition = await RegisterLookup.OfRecordAsync(db, record, ct);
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

public sealed class VoidRegisterRecordHandler(IAppDbContext db) : ICommandHandler<VoidRegisterRecordCommand>
{
    public async Task Handle(VoidRegisterRecordCommand c, CancellationToken ct)
    {
        var record = await RegisterLookup.RecordAsync(db, c.RecordId, ct);
        record.Void(c.Reason);
        await db.SaveChangesAsync(ct);
    }
}
