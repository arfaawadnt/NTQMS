namespace NT.QAMS.Domain.Navigation;

/// <summary>A menu view the platform ships, as its code definition.</summary>
/// <param name="Code">Stable view code.</param>
/// <param name="Name">Display name shown to platform administrators.</param>
/// <param name="Groups">The modules of the view, in sidebar order.</param>
/// <param name="Hidden">
/// Pages the view deliberately leaves out of the menu. Listed so that every
/// catalogue page is either placed or knowingly hidden — a newly released page
/// cannot be forgotten by a view without a test failing.
/// </param>
public sealed record SystemMenuViewDefinition(
    string Code, string Name, IReadOnlyList<MenuViewGroup> Groups, IReadOnlyList<string> Hidden);

/// <summary>
/// The menu views shipped with the product: NT Standard and one per accreditation
/// vision. Each arranges the same pages; none adds or removes a capability.
/// <para>
/// Module names and the page names a view changes are i18n keys
/// (<c>menu.{view}.group.{module}</c>, <c>menu.{view}.page.{page}</c>) that the SPA
/// carries in English, Arabic and French.
/// </para>
/// <para>
/// The chapter and clause references in the names come from the frameworks'
/// published structure and must be checked against the edition a client is
/// surveyed on before that client is moved to the view.
/// </para>
/// </summary>
public static class SystemMenuViewCatalog
{
    public const string Gahar = "gahar";
    public const string Who = "who";
    public const string Iso = "iso";

    /// <summary>The method-evaluation pages, which every view keeps together and in this order.</summary>
    private static readonly string[] MethodEvaluation =
    [
        "validation-studies", "method-comparisons", "precision-studies", "linearity-studies",
        "detection-limits", "reference-intervals", "sigma-metrics", "outlier-screenings",
        "carryover-studies", "lot-comparisons", "interference-studies", "instrument-comparabilities",
        "uncertainty",
    ];

    /// <summary>Clinical-governance pages a laboratory-only view does not offer.</summary>
    private static readonly string[] HospitalOnly =
        ["incidents", "patient-safety", "infection-control", "observation-audits", "mortality-review", "credentialing"];

    /// <summary>Registers the GAHAR handbook has no requirement for.</summary>
    private static readonly string[] GaharLeavesOut =
    [
        "reg-biosafety-risk-assessments", "reg-service-agreements", "reg-opportunities",
        "reg-oot-impact-assessments", "reg-traceability-chains",
    ];

    /// <summary>Confidential registers only the GAHAR handbook asks for.</summary>
    private static readonly string[] GaharOnlyRegisters =
        ["reg-performance-appraisals", "reg-staffing-plans", "reg-budget-reviews"];

    /// <summary>Registers the WHO quality system essentials have no requirement for.</summary>
    private static readonly string[] WhoLeavesOut =
        ["reg-continuity-plans", "reg-opportunities", "reg-traceability-chains", .. GaharOnlyRegisters];

    /// <summary>Every shipped view; NT Standard first.</summary>
    public static readonly IReadOnlyList<SystemMenuViewDefinition> All =
    [
        new(StandardMenuView.Code, StandardMenuView.Name, StandardMenuView.Groups(), []),
        GaharView(),
        WhoView(),
        IsoView(),
    ];

    /// <summary>GAHAR hospital view: one module per GAHAR chapter.</summary>
    private static SystemMenuViewDefinition GaharView() => new(
        Gahar,
        "GAHAR",
        [
            Overview(),
            Module(Gahar, "apc", ["standards"], renamed: ["standards"]),
            Module(Gahar, "pcc", ["complaints", "surveys", "feedback"], renamed: ["complaints", "surveys"]),
            Module(Gahar, "das",
                ["qc", "reg-qc-exceptions", .. MethodEvaluation, "pt-plans", "proficiency-tests",
                    "reg-alternative-assessments", "reference-standards", "reg-reagent-lot-acceptance"],
                renamed: ["qc", "proficiency-tests"]),
            Module(Gahar, "efs",
                ["eoc", "monitoring", "equipment", "reg-hazardous-materials", "reg-waste-management",
                    "reg-continuity-plans"],
                renamed: ["monitoring", "equipment"]),
            Module(Gahar, "ipc", ["infection-control", "observation-audits"]),
            Module(Gahar, "ogm",
                ["quality-policy", "quality-objectives", "committees", "management-reviews", "suppliers",
                    "reg-purchase-quality-reviews", "reg-referral-laboratories", "reg-budget-reviews", "org-context",
                    "conflicts"],
                renamed: ["suppliers"]),
            Module(Gahar, "wfm",
                ["credentialing", "competencies", "authorizations", "training", "training-catalogue",
                    "reg-staffing-plans", "reg-performance-appraisals"],
                renamed: ["credentialing", "competencies"]),
            Module(Gahar, "imt",
                ["documents", "records", "registers", "reg-external-documents", "access-reviews", "integration",
                    "reg-lis-validations", "reg-interface-verifications"],
                renamed: ["documents"]),
            Module(Gahar, "qpi",
                ["incidents", "nonconformances", "indicators", "risks", "fmea", "audits", "audit-programs",
                    "changes", "patient-safety", "mortality-review"],
                renamed: ["incidents", "nonconformances", "risks", "audits"]),
            Administration(except: ["access-reviews", "integration"]),
        ],
        Hidden: GaharLeavesOut);

    /// <summary>WHO laboratory view: one module per Quality System Essential.</summary>
    private static SystemMenuViewDefinition WhoView() => new(
        Who,
        "WHO",
        [
            Overview(),
            Module(Who, "qse1",
                ["quality-policy", "quality-objectives", "management-reviews", "committees", "org-context",
                    "conflicts"]),
            Module(Who, "qse2", ["competencies", "authorizations", "training", "training-catalogue"],
                renamed: ["competencies"]),
            Module(Who, "qse3", ["equipment", "reference-standards", "reg-oot-impact-assessments"]),
            Module(Who, "qse4",
                ["suppliers", "lot-comparisons", "reg-purchase-quality-reviews", "reg-reagent-lot-acceptance",
                    "reg-referral-laboratories"],
                renamed: ["suppliers", "lot-comparisons"]),
            Module(Who, "qse5", ["qc", "reg-qc-exceptions", .. MethodEvaluation.Where(p => p != "lot-comparisons")],
                renamed: ["qc"]),
            Module(Who, "qse6", ["integration", "reg-lis-validations", "reg-interface-verifications"]),
            Module(Who, "qse7", ["documents", "records", "registers", "reg-external-documents"],
                renamed: ["documents"]),
            Module(Who, "qse8", ["nonconformances"], renamed: ["nonconformances"]),
            Module(Who, "qse9",
                ["audits", "audit-programs", "pt-plans", "proficiency-tests", "reg-alternative-assessments", "standards"],
                renamed: ["audits", "pt-plans", "proficiency-tests", "standards"]),
            Module(Who, "qse10", ["indicators", "risks", "fmea", "changes"], renamed: ["indicators", "risks"]),
            Module(Who, "qse11", ["complaints", "surveys", "feedback", "reg-service-agreements"],
                renamed: ["complaints"]),
            Module(Who, "qse12",
                ["monitoring", "eoc", "reg-hazardous-materials", "reg-waste-management",
                    "reg-biosafety-risk-assessments"],
                renamed: ["monitoring", "eoc"]),
            Administration(except: ["integration"]),
        ],
        Hidden: [.. HospitalOnly, .. WhoLeavesOut]);

    /// <summary>ISO view: one module per ISO 15189:2022 clause 4 to 8.</summary>
    private static SystemMenuViewDefinition IsoView() => new(
        Iso,
        "ISO 15189",
        [
            Overview(),
            Module(Iso, "c4", ["conflicts"], renamed: ["conflicts"]),
            Module(Iso, "c5", ["org-context", "quality-policy", "quality-objectives", "risks", "fmea"],
                renamed: ["org-context", "risks"]),
            Module(Iso, "c6",
                ["competencies", "authorizations", "training", "training-catalogue", "monitoring", "equipment",
                    "reference-standards", "suppliers", "reg-purchase-quality-reviews", "reg-referral-laboratories",
                    "reg-service-agreements", "reg-hazardous-materials", "reg-waste-management",
                    "reg-biosafety-risk-assessments", "reg-oot-impact-assessments", "reg-traceability-chains"],
                renamed: ["competencies", "monitoring", "equipment", "reference-standards", "suppliers"]),
            Module(Iso, "c7",
                ["qc", "reg-qc-exceptions", .. MethodEvaluation, "reg-reagent-lot-acceptance", "pt-plans",
                    "proficiency-tests", "reg-alternative-assessments", "nonconformances", "complaints", "eoc", "reg-lis-validations", "reg-interface-verifications",
                    "reg-continuity-plans"],
                renamed: ["qc", "proficiency-tests", "nonconformances", "eoc"]),
            Module(Iso, "c8",
                ["documents", "records", "registers", "reg-external-documents", "changes", "indicators",
                    "reg-opportunities", "feedback", "surveys", "audits", "audit-programs", "management-reviews",
                    "standards"],
                renamed: ["documents", "records", "changes", "indicators", "surveys", "audits", "standards"]),
            Administration(except: []),
        ],
        Hidden: [.. HospitalOnly, "committees", .. GaharOnlyRegisters]);

    /// <summary>A framework module; <paramref name="renamed"/> pages take the view's own name.</summary>
    private static MenuViewGroup Module(string view, string key, string[] pages, string[]? renamed = null) =>
        new(key,
            $"menu.{view}.group.{key}",
            pages,
            renamed?.ToDictionary(page => page, page => $"menu.{view}.page.{page}", StringComparer.Ordinal));

    /// <summary>The Overview module, identical in every view.</summary>
    private static MenuViewGroup Overview() => Standard(PageCatalog.GroupOverview, except: []);

    /// <summary>The Administration module, less the pages a view files under a chapter of its own.</summary>
    private static MenuViewGroup Administration(string[] except) =>
        Standard(PageCatalog.GroupAdministration, except);

    private static MenuViewGroup Standard(string groupKey, string[] except) =>
        new(groupKey,
            PageCatalog.StandardGroups.Single(g => g.Key == groupKey).LabelKey,
            PageCatalog.Pages
                .Where(p => p.StandardGroup == groupKey && !except.Contains(p.Key))
                .Select(p => p.Key)
                .ToArray());
}
