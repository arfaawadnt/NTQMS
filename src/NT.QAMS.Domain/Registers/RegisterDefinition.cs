using System.Globalization;
using System.Text.RegularExpressions;
using NT.QAMS.SharedKernel.Primitives;

namespace NT.QAMS.Domain.Registers;

/// <summary>A piece of display text in the three languages the application ships.</summary>
public sealed record RegisterText(string En, string Ar, string Fr);

/// <summary>What a register field holds, and so how its value is checked and drawn.</summary>
public enum RegisterFieldType
{
    /// <summary>One line of text.</summary>
    Text,

    /// <summary>Free text over several lines.</summary>
    LongText,

    /// <summary>A decimal number, stored in invariant notation.</summary>
    Number,

    /// <summary>A calendar date, stored as <c>yyyy-MM-dd</c>.</summary>
    Date,

    /// <summary>One value from the field's own list.</summary>
    Choice,

    /// <summary>Yes or no, stored as <c>true</c> / <c>false</c>.</summary>
    YesNo,
}

/// <summary>One selectable value of a <see cref="RegisterFieldType.Choice"/> field.</summary>
/// <param name="Value">Stable stored value; never shown.</param>
/// <param name="Label">What the user sees.</param>
public sealed record RegisterChoice(string Value, RegisterText Label);

/// <summary>One field of a register.</summary>
/// <param name="Key">Stable key the value is stored under.</param>
/// <param name="Label">The field's name on screen.</param>
/// <param name="Type">What the field holds.</param>
/// <param name="Required">Whether a record cannot be saved without it.</param>
/// <param name="Choices">The values of a choice field; null for every other type.</param>
public sealed record RegisterField(
    string Key,
    RegisterText Label,
    RegisterFieldType Type,
    bool Required = false,
    IReadOnlyList<RegisterChoice>? Choices = null);

/// <summary>One stage of a register's pipeline. Records move through the stages in order.</summary>
/// <param name="Key">Stable key stored on the record.</param>
/// <param name="Label">The stage's name on screen.</param>
public sealed record RegisterStage(string Key, RegisterText Label);

/// <summary>
/// The kind of record in another module that a register's records are raised
/// against. A register with a source cannot hold a record that does not point at
/// one real record of that kind.
/// </summary>
public enum RegisterSourceKind
{
    /// <summary>An instrument in the equipment list.</summary>
    Equipment,

    /// <summary>One QC run that violated a control rule.</summary>
    QcRun,

    /// <summary>A year's proficiency-testing plan.</summary>
    PtPlan,

    /// <summary>A reference standard or reference material.</summary>
    ReferenceStandard,
}

/// <summary>Everything that describes a register: its name, numbering, fields and stages.</summary>
/// <param name="Name">The register's built-in name.</param>
/// <param name="RefPrefix">Prefix of its record numbers, e.g. <c>EXD</c> gives <c>EXD-2026-0001</c>.</param>
/// <param name="Frameworks">Accreditation frameworks the register serves; empty means all.</param>
/// <param name="Fields">The fields of a record, in display order.</param>
/// <param name="Stages">The pipeline, first to last. Reaching the last stage closes the record.</param>
/// <param name="Confidential">
/// True for a register whose records only some staff may see (appraisals, budgets):
/// working in it needs the confidential-registers permission on top of the
/// ordinary register permissions.
/// </param>
/// <param name="Source">
/// The kind of record every record of this register is raised against (an
/// instrument, a QC run, …); null for a register that stands on its own.
/// </param>
public sealed record RegisterSpec(
    RegisterText Name,
    string RefPrefix,
    IReadOnlyList<string> Frameworks,
    IReadOnlyList<RegisterField> Fields,
    IReadOnlyList<RegisterStage> Stages,
    bool Confidential = false,
    RegisterSourceKind? Source = null);

/// <summary>
/// Control-plane aggregate: one version of one register the platform ships. NOT
/// tenant-scoped — a definition is a template every client uses, so it lives in
/// the saas schema outside RLS, like a menu view.
/// <para>
/// A stored version never changes. When a release alters a register, a new
/// version is added and new records use it; a record keeps the version it was
/// captured under, so it always reads back with the fields and stage names it
/// was written with.
/// </para>
/// </summary>
public sealed partial class RegisterDefinition : AggregateRoot
{
    public const int MaxCodeLength = 50;
    public const int MaxTextLength = 300;
    public const int MaxLongTextLength = 4000;
    public const int MinStages = 2;

    private const string DateFormat = "yyyy-MM-dd";
    private const string Yes = "true";
    private const string No = "false";

    private RegisterDefinition()
    {
        // EF Core materialization only.
        Code = null!;
        Spec = null!;
    }

    private RegisterDefinition(string code, int version, RegisterSpec spec)
    {
        Code = code;
        Version = version;
        Spec = spec;
    }

    /// <summary>Stable register code; also the last segment of its route.</summary>
    public string Code { get; private set; }

    /// <summary>1 for the first shipped definition, then 2, 3, … per code.</summary>
    public int Version { get; private set; }

    public RegisterSpec Spec { get; private set; }

    /// <summary>The stage a new record starts in.</summary>
    public RegisterStage FirstStage => Spec.Stages[0];

    /// <summary>The stage that closes a record.</summary>
    public RegisterStage FinalStage => Spec.Stages[^1];

    /// <summary>Creates a version of a register after checking it can be stored and drawn.</summary>
    public static RegisterDefinition Create(string code, int version, RegisterSpec spec)
    {
        if (string.IsNullOrWhiteSpace(code) || !KeyPattern().IsMatch(code))
        {
            throw new DomainException("REG-001", "A register code is lower-case letters, digits and dashes, at most 50 characters.");
        }

        if (version < 1)
        {
            throw new DomainException("REG-002", "A register version starts at 1.");
        }

        ArgumentNullException.ThrowIfNull(spec);
        RequireText(spec.Name, "REG-003", "The register name");

        if (string.IsNullOrWhiteSpace(spec.RefPrefix) || !PrefixPattern().IsMatch(spec.RefPrefix))
        {
            throw new DomainException("REG-004", "A register's record prefix is 2 to 6 capital letters.");
        }

        if (spec.Fields is null || spec.Fields.Count == 0)
        {
            throw new DomainException("REG-005", "A register needs at least one field.");
        }

        var fieldKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in spec.Fields)
        {
            if (string.IsNullOrWhiteSpace(field.Key) || !KeyPattern().IsMatch(field.Key) || !fieldKeys.Add(field.Key))
            {
                throw new DomainException("REG-006", $"Field key '{field.Key}' is malformed or used twice.");
            }

            RequireText(field.Label, "REG-007", $"The name of field '{field.Key}'");
            RequireChoices(field);
        }

        if (spec.Stages is null || spec.Stages.Count < MinStages)
        {
            throw new DomainException("REG-010", "A register needs at least two stages: one to start in and one that closes the record.");
        }

        var stageKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var stage in spec.Stages)
        {
            if (string.IsNullOrWhiteSpace(stage.Key) || !KeyPattern().IsMatch(stage.Key) || !stageKeys.Add(stage.Key))
            {
                throw new DomainException("REG-011", $"Stage key '{stage.Key}' is malformed or used twice.");
            }

            RequireText(stage.Label, "REG-012", $"The name of stage '{stage.Key}'");
        }

        return new RegisterDefinition(code, version, spec);
    }

    /// <summary>The position of a stage in the pipeline, or -1 when the register has no such stage.</summary>
    public int StageIndex(string stageKey)
    {
        for (var i = 0; i < Spec.Stages.Count; i++)
        {
            if (Spec.Stages[i].Key == stageKey)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Checks the values of a record against the fields and returns them in stored
    /// form: trimmed, empty values dropped, numbers in invariant notation.
    /// </summary>
    public IReadOnlyDictionary<string, string> Normalize(IReadOnlyDictionary<string, string?>? values)
    {
        var given = values ?? new Dictionary<string, string?>();
        var known = Spec.Fields.ToDictionary(f => f.Key, StringComparer.Ordinal);
        var unknown = given.Keys.Where(k => !known.ContainsKey(k)).ToList();
        if (unknown.Count > 0)
        {
            throw new DomainException("REG-020", $"This register has no field '{string.Join("', '", unknown)}'.");
        }

        var stored = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var field in Spec.Fields)
        {
            var raw = given.TryGetValue(field.Key, out var value) ? value?.Trim() : null;
            if (string.IsNullOrEmpty(raw))
            {
                if (field.Required)
                {
                    throw new DomainException("REG-021", $"'{field.Label.En}' is required.");
                }

                continue;
            }

            stored[field.Key] = NormalizeValue(field, raw);
        }

        return stored;
    }

    private static string NormalizeValue(RegisterField field, string raw)
    {
        switch (field.Type)
        {
            case RegisterFieldType.Number:
                if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
                {
                    throw new DomainException("REG-022", $"'{field.Label.En}' must be a number.");
                }

                return number.ToString(CultureInfo.InvariantCulture);

            case RegisterFieldType.Date:
                if (!DateOnly.TryParseExact(raw, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                {
                    throw new DomainException("REG-023", $"'{field.Label.En}' must be a date written as {DateFormat}.");
                }

                return raw;

            case RegisterFieldType.Choice:
                if (field.Choices!.All(c => c.Value != raw))
                {
                    throw new DomainException("REG-024", $"'{raw}' is not one of the values of '{field.Label.En}'.");
                }

                return raw;

            case RegisterFieldType.YesNo:
                if (raw is not (Yes or No))
                {
                    throw new DomainException("REG-025", $"'{field.Label.En}' must be yes or no.");
                }

                return raw;

            default:
                var limit = field.Type == RegisterFieldType.LongText ? MaxLongTextLength : MaxTextLength;
                if (raw.Length > limit)
                {
                    throw new DomainException("REG-026", $"'{field.Label.En}' must not exceed {limit} characters.");
                }

                return raw;
        }
    }

    private static void RequireText(RegisterText? text, string code, string what)
    {
        if (text is null
            || string.IsNullOrWhiteSpace(text.En)
            || string.IsNullOrWhiteSpace(text.Ar)
            || string.IsNullOrWhiteSpace(text.Fr))
        {
            throw new DomainException(code, $"{what} is needed in English, Arabic and French.");
        }
    }

    private static void RequireChoices(RegisterField field)
    {
        if (field.Type != RegisterFieldType.Choice)
        {
            if (field.Choices is { Count: > 0 })
            {
                throw new DomainException("REG-008", $"Field '{field.Key}' is not a choice field and cannot list values.");
            }

            return;
        }

        if (field.Choices is null
            || field.Choices.Count < 2
            || field.Choices.Any(c => string.IsNullOrWhiteSpace(c.Value) || !KeyPattern().IsMatch(c.Value))
            || field.Choices.Select(c => c.Value).Distinct(StringComparer.Ordinal).Count() != field.Choices.Count)
        {
            throw new DomainException("REG-009", $"Choice field '{field.Key}' needs at least two distinct, well-formed values.");
        }

        foreach (var choice in field.Choices)
        {
            RequireText(choice.Label, "REG-007", $"The name of value '{choice.Value}' of field '{field.Key}'");
        }
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,49}$")]
    private static partial Regex KeyPattern();

    [GeneratedRegex("^[A-Z]{2,6}$")]
    private static partial Regex PrefixPattern();
}
