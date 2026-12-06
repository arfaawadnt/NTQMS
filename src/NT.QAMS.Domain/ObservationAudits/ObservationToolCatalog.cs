namespace NT.QAMS.Domain.ObservationAudits;

/// <summary>
/// One observation tool the platform ships: what is watched, and the criteria the
/// observer counts opportunities against.
/// </summary>
/// <param name="Code">Stable tool code, stored on every audit.</param>
/// <param name="Criteria">Stable criterion keys, in the order they are shown.</param>
public sealed record ObservationTool(string Code, IReadOnlyList<string> Criteria);

/// <summary>
/// The observation tools shipped with the product. Tools are code, not client data:
/// every client counts the same things the same way, so compliance figures compare
/// across units and clients. The names shown on screen are translation keys held by
/// the interface (<c>obs.tool.{code}</c>, <c>obs.crit.{code}.{criterion}</c>).
/// <para>
/// A criterion key is never renamed or removed once released — stored audits refer
/// to it. A later release may only add criteria or tools.
/// </para>
/// </summary>
public static class ObservationToolCatalog
{
    public const string HandHygiene = "hand-hygiene";
    public const string PatientIdentification = "patient-identification";
    public const string IpcCompliance = "ipc-compliance";
    public const string HighAlertMedication = "high-alert-medication";
    public const string Consent = "consent";

    /// <summary>Every shipped tool, in display order.</summary>
    public static readonly IReadOnlyList<ObservationTool> All =
    [
        // The five moments for hand hygiene.
        new(HandHygiene,
            ["before-patient", "before-aseptic", "after-body-fluid", "after-patient", "after-surroundings"]),
        new(PatientIdentification,
            ["wristband-present", "before-medication", "before-specimen", "before-procedure", "before-transfusion"]),
        new(IpcCompliance,
        [
            "ppe-use", "sharps-disposal", "waste-segregation", "aseptic-technique",
            "isolation-precautions", "environmental-cleaning",
        ]),
        new(HighAlertMedication,
            ["separate-storage", "labelled", "look-alike-separated", "electrolytes-controlled", "double-check"]),
        new(Consent,
        [
            "form-present", "procedure-named", "risks-explained", "signed-by-patient",
            "signed-by-physician", "before-procedure",
        ]),
    ];

    /// <summary>The tool with this code, or null when the product ships no such tool.</summary>
    public static ObservationTool? Find(string? code) =>
        All.FirstOrDefault(t => string.Equals(t.Code, code, StringComparison.Ordinal));
}
