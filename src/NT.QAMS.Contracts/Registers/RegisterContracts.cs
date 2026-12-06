namespace NT.QAMS.Contracts.Registers;

// ── Definitions ──────────────────────────────────────────────────────────────

/// <summary>Display text in the three shipped languages.</summary>
public sealed record RegisterTextDto(string En, string Ar, string Fr);

public sealed record RegisterChoiceDto(string Value, RegisterTextDto Label);

/// <param name="Type">Text, LongText, Number, Date, Choice or YesNo.</param>
public sealed record RegisterFieldDto(
    string Key, RegisterTextDto Label, string Type, bool Required, IReadOnlyList<RegisterChoiceDto> Choices);

public sealed record RegisterStageDto(string Key, RegisterTextDto Label);

/// <summary>One version of a register: what a record of it holds and the stages it passes through.</summary>
/// <param name="Source">
/// Equipment, QcRun, PtPlan or ReferenceStandard when every record is raised against
/// a record of that kind; null for a register that stands on its own.
/// </param>
public sealed record RegisterDefinitionDto(
    Guid Id,
    string Code,
    int Version,
    RegisterTextDto Name,
    string RefPrefix,
    IReadOnlyList<string> Frameworks,
    IReadOnlyList<RegisterFieldDto> Fields,
    IReadOnlyList<RegisterStageDto> Stages,
    bool Confidential,
    string? Source);

/// <summary>A record in another module that a register record can be raised against.</summary>
public sealed record RegisterSourceOptionDto(Guid Id, string Label);

/// <summary>A register in the list of registers, with how many records the client holds in it.</summary>
public sealed record RegisterSummaryDto(
    string Code,
    RegisterTextDto Name,
    string RefPrefix,
    IReadOnlyList<string> Frameworks,
    int OpenRecords,
    int TotalRecords,
    bool Confidential);

// ── Records ──────────────────────────────────────────────────────────────────

/// <param name="SourceId">
/// The record this one is raised against, in a register that has a source. Read
/// when the record is created; a record's source never changes afterwards.
/// </param>
public sealed record SaveRegisterRecordRequest(
    string Title,
    IReadOnlyDictionary<string, string?>? Values,
    Guid? OwnerUserId,
    DateOnly? DueDate,
    Guid? SourceId = null);

/// <summary>An optional comment kept with a stage change.</summary>
public sealed record RegisterStageCommentRequest(string? Comment);

public sealed record VoidRegisterRecordRequest(string Reason);

/// <summary>Attaches a file already uploaded through the files API.</summary>
public sealed record AttachRegisterEvidenceRequest(Guid FileId);

/// <summary>Links the record to a nonconformance, named by its number (for example NC-2026-0007).</summary>
public sealed record LinkRegisterRecordNcRequest(string NcRef);

public sealed record RegisterEvidenceDto(Guid Id, Guid FileId, string FileName, Guid AddedByUserId, DateTimeOffset AddedAtUtc);

public sealed record RegisterRecordListItemDto(
    Guid Id,
    string RecordRef,
    string Title,
    string StageKey,
    RegisterTextDto? StageLabel,
    string Status,
    Guid? OwnerUserId,
    DateOnly? DueDate,
    DateTimeOffset CreatedAtUtc);

public sealed record RegisterStageChangeDto(
    string FromStage, string ToStage, Guid ByUserId, DateTimeOffset AtUtc, string? Comment);

/// <summary>
/// A record with the definition version it was captured under, so it is always
/// drawn with the fields and stage names it was written with.
/// </summary>
public sealed record RegisterRecordDetailDto(
    Guid Id,
    string RecordRef,
    string Title,
    IReadOnlyDictionary<string, string> Values,
    string StageKey,
    string Status,
    Guid? OwnerUserId,
    DateOnly? DueDate,
    string? VoidReason,
    DateTimeOffset CreatedAtUtc,
    string? CreatedBy,
    RegisterDefinitionDto Definition,
    IReadOnlyList<RegisterStageChangeDto> History,
    IReadOnlyList<RegisterEvidenceDto> Evidence,
    Guid? LinkedNcId,
    string? LinkedNcRef,
    string? SourceKind,
    Guid? SourceId,
    string? SourceRef);

/// <summary>A register record as it is listed on the page of the record it was raised against.</summary>
public sealed record LinkedRegisterRecordDto(
    Guid Id,
    string RegisterCode,
    RegisterTextDto RegisterName,
    string RecordRef,
    string Title,
    RegisterTextDto? StageLabel,
    string Status,
    Guid SourceId,
    string SourceRef,
    DateTimeOffset CreatedAtUtc);
