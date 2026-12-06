using NT.QAMS.SharedKernel.MultiTenancy;
using NT.QAMS.SharedKernel.Primitives;

namespace NT.QAMS.Domain.Registers;

/// <summary>Where a register record stands.</summary>
public enum RegisterRecordStatus
{
    /// <summary>Being prepared or reviewed; can be edited and moved between stages.</summary>
    Open,

    /// <summary>Reached the register's last stage; cannot be changed.</summary>
    Closed,

    /// <summary>Withdrawn with a reason before it was closed; kept for the trail.</summary>
    Voided,
}

/// <summary>One move of a record between stages, kept as its history.</summary>
public sealed class RegisterStageChange : Entity
{
    internal RegisterStageChange(string fromStage, string toStage, Guid byUserId, DateTimeOffset atUtc, string? comment)
    {
        FromStage = fromStage;
        ToStage = toStage;
        ByUserId = byUserId;
        AtUtc = atUtc;
        Comment = comment;
    }

    private RegisterStageChange()
    {
        FromStage = null!;
        ToStage = null!;
    }

    public string FromStage { get; private set; }
    public string ToStage { get; private set; }
    public Guid ByUserId { get; private set; }
    public DateTimeOffset AtUtc { get; private set; }
    public string? Comment { get; private set; }
}

/// <summary>A stored file attached to a record as evidence.</summary>
public sealed class RegisterEvidence : Entity
{
    internal RegisterEvidence(Guid fileId, string fileName, Guid addedByUserId, DateTimeOffset addedAtUtc)
    {
        FileId = fileId;
        FileName = fileName;
        AddedByUserId = addedByUserId;
        AddedAtUtc = addedAtUtc;
    }

    private RegisterEvidence()
    {
        FileName = null!;
    }

    public Guid FileId { get; private set; }
    public string FileName { get; private set; }
    public Guid AddedByUserId { get; private set; }
    public DateTimeOffset AddedAtUtc { get; private set; }
}

/// <summary>The record in another module that a register record is raised against.</summary>
/// <param name="Id">That record's id.</param>
/// <param name="Label">How it reads to a user (its number and name), kept on the register record as written.</param>
public sealed record RegisterSourceLink(Guid Id, string Label);

public sealed record RegisterEvidenceAttached(Guid RecordId, string RecordRef, Guid FileId, string FileName) : DomainEvent;

public sealed record RegisterEvidenceRemoved(Guid RecordId, string RecordRef, Guid FileId) : DomainEvent;

public sealed record RegisterRecordLinkedToNc(Guid RecordId, string RecordRef, Guid NcId, string NcRef) : DomainEvent;

public sealed record RegisterRecordUnlinkedFromNc(Guid RecordId, string RecordRef, Guid NcId) : DomainEvent;

public sealed record RegisterRecordCreated(Guid RecordId, string RegisterCode, string RecordRef) : DomainEvent;

public sealed record RegisterRecordStageChanged(Guid RecordId, string RecordRef, string FromStage, string ToStage) : DomainEvent;

public sealed record RegisterRecordClosed(Guid RecordId, string RegisterCode, string RecordRef) : DomainEvent;

public sealed record RegisterRecordVoided(Guid RecordId, string RegisterCode, string RecordRef, string Reason) : DomainEvent;

/// <summary>
/// One entry in a register: a title, the values of the register's fields, an
/// optional owner and due date, and its place in the register's stage pipeline.
/// <para>
/// A record stays on the definition version it was created under. It moves one
/// stage at a time; reaching the last stage closes it, and a closed record cannot
/// be edited, moved or voided — a correction is a new record.
/// </para>
/// <para>
/// While it is open a record can carry evidence files and can point at the
/// nonconformance (and so the CAPA) raised because of it.
/// </para>
/// <para>
/// In a register that has a source, a record is raised against one record of
/// that kind — an instrument, a QC run — and keeps pointing at it for good: the
/// source is set when the record is created and never changes.
/// </para>
/// </summary>
public sealed class RegisterRecord : AggregateRoot, ITenantScoped
{
    public const int MaxTitleLength = 300;
    public const int MaxCommentLength = 1000;
    public const int MaxRefLength = 30;
    public const int MaxEvidenceFiles = 20;
    public const int MaxFileNameLength = 255;
    public const int MaxSourceRefLength = 300;

    private readonly List<RegisterStageChange> _history = [];
    private readonly List<RegisterEvidence> _evidence = [];

    private RegisterRecord()
    {
        RegisterCode = null!;
        RecordRef = null!;
        Title = null!;
        StageKey = null!;
        Values = null!;
    }

    public Guid TenantId { get; set; }

    /// <summary>The definition version this record was captured under.</summary>
    public Guid DefinitionId { get; private set; }

    public string RegisterCode { get; private set; }
    public string RecordRef { get; private set; }
    public string Title { get; private set; }

    /// <summary>Field key to stored value; a field left empty has no entry.</summary>
    public IReadOnlyDictionary<string, string> Values { get; private set; }

    public string StageKey { get; private set; }
    public RegisterRecordStatus Status { get; private set; }
    public Guid? OwnerUserId { get; private set; }
    public DateOnly? DueDate { get; private set; }
    public string? VoidReason { get; private set; }

    /// <summary>The nonconformance raised because of this record, if any.</summary>
    public Guid? LinkedNcId { get; private set; }

    /// <summary>That nonconformance's number, kept so the record reads without a lookup.</summary>
    public string? LinkedNcRef { get; private set; }

    /// <summary>The kind of record this one is raised against; null in a register without a source.</summary>
    public RegisterSourceKind? SourceKind { get; private set; }

    /// <summary>The record this one is raised against.</summary>
    public Guid? SourceId { get; private set; }

    /// <summary>How that record read when this one was created, kept so it reads without a lookup.</summary>
    public string? SourceRef { get; private set; }

    public IReadOnlyList<RegisterStageChange> History => _history.AsReadOnly();

    public IReadOnlyList<RegisterEvidence> Evidence => _evidence.AsReadOnly();

    public static RegisterRecord Create(
        RegisterDefinition definition,
        string recordRef,
        string title,
        IReadOnlyDictionary<string, string?>? values,
        Guid? ownerUserId,
        DateOnly? dueDate,
        RegisterSourceLink? source = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (string.IsNullOrWhiteSpace(recordRef))
        {
            throw new DomainException("REG-030", "A record number is required.");
        }

        var kind = definition.Spec.Source;
        if (kind is null && source is not null)
        {
            throw new DomainException("REG-050", "This register's records are not raised against another record.");
        }

        if (kind is not null && (source is null || source.Id == Guid.Empty || string.IsNullOrWhiteSpace(source.Label)))
        {
            throw new DomainException("REG-049", "Choose the record this one is raised against.");
        }

        var label = source?.Label.Trim();

        var record = new RegisterRecord
        {
            DefinitionId = definition.Id,
            RegisterCode = definition.Code,
            RecordRef = recordRef.Trim(),
            Title = NormalizeTitle(title),
            Values = definition.Normalize(values),
            StageKey = definition.FirstStage.Key,
            Status = RegisterRecordStatus.Open,
            OwnerUserId = ownerUserId,
            DueDate = dueDate,
            SourceKind = kind,
            SourceId = source?.Id,
            SourceRef = label is { Length: > MaxSourceRefLength } ? label[..MaxSourceRefLength] : label,
        };
        record.Raise(new RegisterRecordCreated(record.Id, record.RegisterCode, record.RecordRef));
        return record;
    }

    /// <summary>Replaces the title, values, owner and due date of an open record.</summary>
    public void Update(
        RegisterDefinition definition,
        string title,
        IReadOnlyDictionary<string, string?>? values,
        Guid? ownerUserId,
        DateOnly? dueDate)
    {
        RequireOpen();
        RequireOwnDefinition(definition);

        Title = NormalizeTitle(title);
        Values = definition.Normalize(values);
        OwnerUserId = ownerUserId;
        DueDate = dueDate;
    }

    /// <summary>
    /// Moves an open record to the next stage. The move into the last stage is
    /// <see cref="Close"/>, which is a separately authorised act.
    /// </summary>
    public void Advance(RegisterDefinition definition, Guid byUserId, DateTimeOffset atUtc, string? comment)
    {
        var index = CurrentIndex(definition);
        if (index >= definition.Spec.Stages.Count - 2)
        {
            throw new InvalidStateTransitionException(
                "REG-033", "The next stage closes this record. Close it instead of moving it on.");
        }

        MoveTo(definition.Spec.Stages[index + 1].Key, byUserId, atUtc, NormalizeComment(comment));
    }

    /// <summary>Returns an open record to the previous stage, saying why.</summary>
    public void SendBack(RegisterDefinition definition, Guid byUserId, DateTimeOffset atUtc, string comment)
    {
        var index = CurrentIndex(definition);
        if (index == 0)
        {
            throw new InvalidStateTransitionException("REG-034", "This record is already at its first stage.");
        }

        var reason = NormalizeComment(comment)
            ?? throw new DomainException("REG-035", "Say why the record is sent back.");
        MoveTo(definition.Spec.Stages[index - 1].Key, byUserId, atUtc, reason);
    }

    /// <summary>
    /// Moves a record from the stage before last into the last stage, which
    /// closes it for good.
    /// </summary>
    public void Close(RegisterDefinition definition, Guid byUserId, DateTimeOffset atUtc, string? comment)
    {
        var index = CurrentIndex(definition);
        if (index != definition.Spec.Stages.Count - 2)
        {
            throw new InvalidStateTransitionException(
                "REG-036", "A record is closed from the stage before last; move it there first.");
        }

        MoveTo(definition.FinalStage.Key, byUserId, atUtc, NormalizeComment(comment));
        Status = RegisterRecordStatus.Closed;
        Raise(new RegisterRecordClosed(Id, RegisterCode, RecordRef));
    }

    /// <summary>Withdraws an open record. The reason is kept with it.</summary>
    public void Void(string reason)
    {
        RequireOpen();
        VoidReason = NormalizeComment(reason)
            ?? throw new DomainException("REG-038", "A reason is required to void a record.");
        Status = RegisterRecordStatus.Voided;
        Raise(new RegisterRecordVoided(Id, RegisterCode, RecordRef, VoidReason));
    }

    /// <summary>Attaches a stored file to an open record as evidence.</summary>
    public Guid AttachEvidence(Guid fileId, string fileName, Guid byUserId, DateTimeOffset atUtc)
    {
        RequireOpen();
        if (fileId == Guid.Empty || string.IsNullOrWhiteSpace(fileName))
        {
            throw new DomainException("REG-042", "An evidence file and its name are required.");
        }

        if (byUserId == Guid.Empty)
        {
            throw new DomainException("REG-040", "Attaching evidence must name who did it.");
        }

        if (_evidence.Any(e => e.FileId == fileId))
        {
            throw new DomainException("REG-043", "That file is already attached to this record.");
        }

        if (_evidence.Count >= MaxEvidenceFiles)
        {
            throw new DomainException("REG-044", $"A record holds at most {MaxEvidenceFiles} evidence files.");
        }

        var name = fileName.Trim();
        var evidence = new RegisterEvidence(
            fileId, name.Length > MaxFileNameLength ? name[..MaxFileNameLength] : name, byUserId, atUtc);
        _evidence.Add(evidence);
        Raise(new RegisterEvidenceAttached(Id, RecordRef, fileId, evidence.FileName));
        return evidence.Id;
    }

    /// <summary>Detaches an evidence file from an open record. The stored file itself is kept.</summary>
    public void RemoveEvidence(Guid evidenceId)
    {
        RequireOpen();
        var evidence = _evidence.FirstOrDefault(e => e.Id == evidenceId)
            ?? throw new DomainException("REG-045", "Evidence file not found on this record.");
        _evidence.Remove(evidence);
        Raise(new RegisterEvidenceRemoved(Id, RecordRef, evidence.FileId));
    }

    /// <summary>Points an open record at the nonconformance raised because of it.</summary>
    public void LinkNonconformance(Guid ncId, string ncRef)
    {
        RequireOpen();
        if (ncId == Guid.Empty || string.IsNullOrWhiteSpace(ncRef))
        {
            throw new DomainException("REG-046", "A nonconformance and its number are required.");
        }

        if (LinkedNcId == ncId)
        {
            return;
        }

        LinkedNcId = ncId;
        LinkedNcRef = ncRef.Trim();
        Raise(new RegisterRecordLinkedToNc(Id, RecordRef, ncId, LinkedNcRef));
    }

    /// <summary>Removes the link to a nonconformance from an open record.</summary>
    public void UnlinkNonconformance()
    {
        RequireOpen();
        if (LinkedNcId is not { } ncId)
        {
            throw new DomainException("REG-047", "This record is not linked to a nonconformance.");
        }

        LinkedNcId = null;
        LinkedNcRef = null;
        Raise(new RegisterRecordUnlinkedFromNc(Id, RecordRef, ncId));
    }

    private int CurrentIndex(RegisterDefinition definition)
    {
        RequireOpen();
        RequireOwnDefinition(definition);
        var index = definition.StageIndex(StageKey);
        if (index < 0)
        {
            throw new DomainException("REG-039", "The record's stage is not part of its register.");
        }

        return index;
    }

    private void MoveTo(string stageKey, Guid byUserId, DateTimeOffset atUtc, string? comment)
    {
        if (byUserId == Guid.Empty)
        {
            throw new DomainException("REG-040", "A stage change must name who made it.");
        }

        _history.Add(new RegisterStageChange(StageKey, stageKey, byUserId, atUtc, comment));
        Raise(new RegisterRecordStageChanged(Id, RecordRef, StageKey, stageKey));
        StageKey = stageKey;
    }

    private void RequireOpen()
    {
        if (Status != RegisterRecordStatus.Open)
        {
            throw new InvalidStateTransitionException(
                "REG-031", $"This record is {Status.ToString().ToLowerInvariant()} and cannot be changed.");
        }
    }

    private void RequireOwnDefinition(RegisterDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.Id != DefinitionId)
        {
            throw new DomainException("REG-037", "The record must be handled with the register version it was created under.");
        }
    }

    private static string NormalizeTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("REG-032", "A record title is required.");
        }

        var trimmed = title.Trim();
        if (trimmed.Length > MaxTitleLength)
        {
            throw new DomainException("REG-032", $"A record title must not exceed {MaxTitleLength} characters.");
        }

        return trimmed;
    }

    private static string? NormalizeComment(string? comment)
    {
        if (string.IsNullOrWhiteSpace(comment))
        {
            return null;
        }

        var trimmed = comment.Trim();
        if (trimmed.Length > MaxCommentLength)
        {
            throw new DomainException("REG-041", $"A comment or reason must not exceed {MaxCommentLength} characters.");
        }

        return trimmed;
    }
}
