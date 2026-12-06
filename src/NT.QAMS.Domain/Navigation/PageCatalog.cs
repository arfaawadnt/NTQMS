using NT.QAMS.Domain.Authorization;

namespace NT.QAMS.Domain.Navigation;

/// <summary>
/// One navigable page of the tenant application, as the menu knows it.
/// </summary>
/// <param name="Key">Stable identifier a menu view places; never localised, never renamed.</param>
/// <param name="LabelKey">i18n key of the page's built-in name.</param>
/// <param name="StandardGroup">The module the page sits in under the NT Standard view.</param>
/// <param name="RequiredPermission">
/// Permission the caller must hold for the page to be offered, or null when every
/// tenant user is offered it. This is affordance only — each endpoint behind the
/// page enforces its own permission independently.
/// </param>
public sealed record PageDefinition(string Key, string LabelKey, string StandardGroup, string? RequiredPermission);

/// <summary>A module (sidebar group) of the NT Standard view.</summary>
/// <param name="Key">Stable group identifier.</param>
/// <param name="LabelKey">i18n key of the group's built-in name.</param>
public sealed record PageGroupDefinition(string Key, string LabelKey);

/// <summary>
/// The single source of truth for every page a menu view can place.
/// <para>
/// Pages are <b>code-defined, not data-defined</b>, for the same reason permissions
/// are: each key is wired to a real route. A menu view decides only where a page
/// sits and whether it shows, so re-arranging a client's menu can never change a
/// URL, a permission key or an audit-trail reference.
/// </para>
/// <para>
/// The order of <see cref="Pages"/> within a group is the NT Standard order. The
/// SPA carries a mirror of this list (<c>core/page-catalogue.ts</c>) that adds the
/// route and icon; <c>PageCatalogueParityTests</c> fails the build if the two drift.
/// </para>
/// </summary>
public static class PageCatalog
{
    // ── NT Standard groups ────────────────────────────────────────────────────
    public const string GroupOverview = "overview";
    public const string GroupImprovement = "improvement";
    public const string GroupDocuments = "docs";
    public const string GroupRegisters = "registers";
    public const string GroupClinical = "clinical";
    public const string GroupRisk = "risk";
    public const string GroupResources = "resources";
    public const string GroupPeople = "people";
    public const string GroupAnalytical = "analytical";
    public const string GroupAdministration = "admin";

    /// <summary>The NT Standard modules, in sidebar order.</summary>
    public static readonly IReadOnlyList<PageGroupDefinition> StandardGroups =
    [
        new(GroupOverview, "nav.groupOverview"),
        new(GroupImprovement, "nav.groupImprovement"),
        new(GroupDocuments, "nav.groupDocs"),
        new(GroupRegisters, "nav.groupRegisters"),
        new(GroupClinical, "nav.groupClinical"),
        new(GroupRisk, "nav.groupRisk"),
        new(GroupResources, "nav.groupResources"),
        new(GroupPeople, "nav.groupPeople"),
        new(GroupAnalytical, "nav.groupAnalytical"),
        new(GroupAdministration, "nav.groupAdmin"),
    ];

    /// <summary>Every placeable page, grouped and ordered as the NT Standard view shows them.</summary>
    public static readonly IReadOnlyList<PageDefinition> Pages =
    [
        // ── Overview ─────────────────────────────────────────────────────────
        new("dashboard", "nav.dashboard", GroupOverview, null),
        new("quality-analytics", "nav.qualityAnalytics", GroupOverview, View(PermissionCatalog.Reports)),
        new("tasks", "nav.tasks", GroupOverview, null),
        new("notifications", "nav.notifications", GroupOverview, null),
        new("manual", "nav.manual", GroupOverview, null),

        // ── Quality & improvement ────────────────────────────────────────────
        new("incidents", "nav.incidents", GroupImprovement, null),
        new("nonconformances", "nav.nc", GroupImprovement, null),
        new("complaints", "nav.complaints", GroupImprovement, null),
        new("surveys", "nav.surveys", GroupImprovement, null),
        new("feedback", "nav.feedback", GroupImprovement, null),
        new("audits", "nav.audits", GroupImprovement, null),
        new("audit-programs", "nav.auditPrograms", GroupImprovement, null),
        new("quality-objectives", "nav.objectives", GroupImprovement, null),
        new("indicators", "nav.indicators", GroupImprovement, null),
        new("changes", "nav.changes", GroupImprovement, null),
        new("management-reviews", "nav.reviews", GroupImprovement, null),
        new("committees", "nav.committees", GroupImprovement, null),

        // ── Documents & records ──────────────────────────────────────────────
        new("quality-policy", "nav.qualityPolicy", GroupDocuments, null),
        new("documents", "nav.documents", GroupDocuments, null),
        new("records", "nav.records", GroupDocuments, null),

        // ── Registers ────────────────────────────────────────────────────────
        // One page per register the platform ships (key "reg-" + register code),
        // after the overview that lists them all. RegisterPageParityTests keeps
        // this block in step with SystemRegisterCatalog.
        new("registers", "nav.registers", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-external-documents", "nav.reg.externalDocuments", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-hazardous-materials", "nav.reg.hazardousMaterials", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-waste-management", "nav.reg.wasteManagement", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-biosafety-risk-assessments", "nav.reg.biosafetyRiskAssessments", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-continuity-plans", "nav.reg.continuityPlans", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-purchase-quality-reviews", "nav.reg.purchaseQualityReviews", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-reagent-lot-acceptance", "nav.reg.reagentLotAcceptance", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-referral-laboratories", "nav.reg.referralLaboratories", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-service-agreements", "nav.reg.serviceAgreements", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-opportunities", "nav.reg.opportunities", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-lis-validations", "nav.reg.lisValidations", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-interface-verifications", "nav.reg.interfaceVerifications", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-oot-impact-assessments", "nav.reg.ootImpactAssessments", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-qc-exceptions", "nav.reg.qcExceptions", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-alternative-assessments", "nav.reg.alternativeAssessments", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-traceability-chains", "nav.reg.traceabilityChains", GroupRegisters, View(PermissionCatalog.Registers)),
        new("reg-performance-appraisals", "nav.reg.performanceAppraisals", GroupRegisters, View(PermissionCatalog.ConfidentialRegisters)),
        new("reg-staffing-plans", "nav.reg.staffingPlans", GroupRegisters, View(PermissionCatalog.ConfidentialRegisters)),
        new("reg-budget-reviews", "nav.reg.budgetReviews", GroupRegisters, View(PermissionCatalog.ConfidentialRegisters)),

        // ── Clinical governance ──────────────────────────────────────────────
        new("patient-safety", "nav.patientSafety", GroupClinical, null),
        new("infection-control", "nav.infectionControl", GroupClinical, null),
        new("observation-audits", "nav.observationAudits", GroupClinical, View(PermissionCatalog.ObservationAudits)),
        new("mortality-review", "nav.mortalityReview", GroupClinical, null),
        new("credentialing", "nav.credentialing", GroupClinical, null),
        new("eoc", "nav.eoc", GroupClinical, null),

        // ── Risk & governance ────────────────────────────────────────────────
        new("risks", "nav.risks", GroupRisk, null),
        new("fmea", "nav.fmea", GroupRisk, null),
        new("standards", "nav.accreditation", GroupRisk, null),
        new("conflicts", "nav.coi", GroupRisk, null),
        new("org-context", "nav.ctx", GroupRisk, null),

        // ── Resources ────────────────────────────────────────────────────────
        new("equipment", "nav.equipment", GroupResources, null),
        new("reference-standards", "nav.standards", GroupResources, null),
        new("monitoring", "nav.env", GroupResources, null),
        new("suppliers", "nav.suppliers", GroupResources, null),

        // ── People & competence ──────────────────────────────────────────────
        new("competencies", "nav.competency", GroupPeople, null),
        new("authorizations", "nav.authz", GroupPeople, null),
        new("training", "nav.training", GroupPeople, null),
        new("training-catalogue", "nav.trainingCatalogue", GroupPeople, null),

        // ── Analytical quality ───────────────────────────────────────────────
        new("qc", "nav.qc", GroupAnalytical, null),
        new("validation-studies", "nav.validation", GroupAnalytical, null),
        new("method-comparisons", "nav.mc", GroupAnalytical, null),
        new("precision-studies", "nav.prc", GroupAnalytical, null),
        new("linearity-studies", "nav.lin", GroupAnalytical, null),
        new("detection-limits", "nav.dl", GroupAnalytical, null),
        new("reference-intervals", "nav.ri", GroupAnalytical, null),
        new("sigma-metrics", "nav.sig", GroupAnalytical, null),
        new("outlier-screenings", "nav.out", GroupAnalytical, null),
        new("carryover-studies", "nav.car", GroupAnalytical, null),
        new("lot-comparisons", "nav.lot", GroupAnalytical, null),
        new("interference-studies", "nav.inf", GroupAnalytical, null),
        new("instrument-comparabilities", "nav.icp", GroupAnalytical, null),
        new("uncertainty", "nav.mu", GroupAnalytical, null),
        new("pt-plans", "nav.ptp", GroupAnalytical, null),
        new("proficiency-tests", "nav.pt", GroupAnalytical, null),

        // ── Administration ───────────────────────────────────────────────────
        new("security-settings", "nav.security", GroupAdministration, null),
        new("integration", "nav.integration", GroupAdministration, View(PermissionCatalog.Integration)),
        new("reference-data", "nav.reference", GroupAdministration, null),
        new("notification-rules", "nav.notificationRules", GroupAdministration, Manage(PermissionCatalog.Notifications)),
        new("mail-management", "nav.mailManagement", GroupAdministration, Manage(PermissionCatalog.Notifications)),
        new("compliance", "nav.compliance", GroupAdministration, View(PermissionCatalog.Compliance)),
        new("users", "nav.users", GroupAdministration, View(PermissionCatalog.Users)),
        new("roles", "nav.roles", GroupAdministration, View(PermissionCatalog.RolesPrivileges)),
        new("access-reviews", "nav.accessReviews", GroupAdministration, View(PermissionCatalog.AccessReviews)),
    ];

    /// <summary>
    /// Pages a client's menu must always place: without them a client could not
    /// manage its own users, roles or sign-in security, and would have to ask the
    /// platform for everything.
    /// </summary>
    public static readonly IReadOnlyList<string> AlwaysOffered = ["security-settings", "users", "roles"];

    private static readonly IReadOnlyDictionary<string, PageDefinition> ByKey =
        Pages.ToDictionary(p => p.Key, StringComparer.Ordinal);

    /// <summary>True when the key is a page this build can route to.</summary>
    public static bool IsKnown(string pageKey) => ByKey.ContainsKey(pageKey);

    /// <summary>The page with this key, or null when the build does not know it.</summary>
    public static PageDefinition? Find(string pageKey) => ByKey.GetValueOrDefault(pageKey);

    private static string View(string module) => PermissionCatalog.Key(module, PermissionAction.View);

    private static string Manage(string module) => PermissionCatalog.Key(module, PermissionAction.Manage);
}
