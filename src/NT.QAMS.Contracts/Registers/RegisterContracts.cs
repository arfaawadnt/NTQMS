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
public sealed record RegisterDefinitionDto(
    Guid Id,
    string Code,
    int Version,
    RegisterTextDto Name,
    string RefPrefix,
    IReadOnlyList<string> Frameworks,
    IReadOnlyList<RegisterFieldDto> Fields,
    IReadOnlyList<RegisterStageDto> Stages);

/// <summary>A register in the list of registers, with how many records the client holds in it.</summary>
public sealed record RegisterSummaryDto(
    string Code,
    RegisterTextDto Name,
    string RefPrefix,
    IReadOnlyList<string> Frameworks,
    int OpenRecords,
    int TotalRecords);

// ── Records ──────────────────────────────────────────────────────────────────

public sealed record SaveRegisterRecordRequest(
    string Title,
    IReadOnlyDictionary<string, string?>? Values,
    Guid? OwnerUserId,
    DateOnly? DueDate);

/// <summary>An optional comment kept with a stage change.</summary>
public sealed record RegisterStageCommentRequest(string? Comment);

public sealed record VoidRegisterRecordRequest(string Reason);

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
    IReadOnlyList<RegisterStageChangeDto> History);
