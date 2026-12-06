/**
 * One navigable page of the tenant application, as the sidebar knows it.
 * `page` is the stable key a menu view places; the route, icon and built-in
 * name never change when a client's menu is re-arranged.
 */
export interface PageEntry {
  /** Stable page key shared with the server's PageCatalog. */
  page: string;
  /** Router path the menu item links to. */
  path: string;
  /** Glyph key in `core/nav-icons`. */
  icon: string;
  /** i18n key of the page's built-in name. */
  label: string;
  /** Module the page sits in under the NT Standard view. */
  group: string;
  /** Permission the user must hold to be offered the page; absent = offered to all. */
  permission?: string;
}

/** A module (sidebar group) of the NT Standard view. */
export interface PageGroupEntry {
  key: string;
  label: string;
}

/** The NT Standard modules, in sidebar order. */
export const PAGE_GROUPS: readonly PageGroupEntry[] = [
  { key: 'overview', label: 'nav.groupOverview' },
  { key: 'improvement', label: 'nav.groupImprovement' },
  { key: 'docs', label: 'nav.groupDocs' },
  { key: 'registers', label: 'nav.groupRegisters' },
  { key: 'clinical', label: 'nav.groupClinical' },
  { key: 'risk', label: 'nav.groupRisk' },
  { key: 'resources', label: 'nav.groupResources' },
  { key: 'people', label: 'nav.groupPeople' },
  { key: 'analytical', label: 'nav.groupAnalytical' },
  { key: 'admin', label: 'nav.groupAdmin' },
];

/**
 * Every page a menu view can place, in NT Standard order. This mirrors the
 * server's `PageCatalog` (which is the source of truth for keys, names, groups
 * and permissions) and adds what only the SPA knows: the route and the icon.
 * The backend `PageCatalogueParityTests` reads this file and fails the build if
 * the two drift — keep one entry per line so it stays readable to that test.
 */
export const PAGE_CATALOGUE: readonly PageEntry[] = [
  { page: 'dashboard', path: '/dashboard', icon: 'dashboard', label: 'nav.dashboard', group: 'overview' },
  { page: 'quality-analytics', path: '/quality-analytics', icon: 'analytics', label: 'nav.qualityAnalytics', group: 'overview', permission: 'reports.view' },
  { page: 'tasks', path: '/tasks', icon: 'tasks', label: 'nav.tasks', group: 'overview' },
  { page: 'notifications', path: '/notifications', icon: 'bell', label: 'nav.notifications', group: 'overview' },
  { page: 'manual', path: '/manual', icon: 'manual', label: 'nav.manual', group: 'overview' },

  { page: 'incidents', path: '/incidents', icon: 'incidents', label: 'nav.incidents', group: 'improvement' },
  { page: 'nonconformances', path: '/nonconformances', icon: 'nc', label: 'nav.nc', group: 'improvement' },
  { page: 'complaints', path: '/complaints', icon: 'complaints', label: 'nav.complaints', group: 'improvement' },
  { page: 'surveys', path: '/surveys', icon: 'surveys', label: 'nav.surveys', group: 'improvement' },
  { page: 'feedback', path: '/feedback', icon: 'feedback', label: 'nav.feedback', group: 'improvement' },
  { page: 'audits', path: '/audits', icon: 'audits', label: 'nav.audits', group: 'improvement' },
  { page: 'audit-programs', path: '/audit-programs', icon: 'auditPrograms', label: 'nav.auditPrograms', group: 'improvement' },
  { page: 'quality-objectives', path: '/quality-objectives', icon: 'objectives', label: 'nav.objectives', group: 'improvement' },
  { page: 'indicators', path: '/indicators', icon: 'indicators', label: 'nav.indicators', group: 'improvement' },
  { page: 'changes', path: '/changes', icon: 'changes', label: 'nav.changes', group: 'improvement' },
  { page: 'management-reviews', path: '/management-reviews', icon: 'reviews', label: 'nav.reviews', group: 'improvement' },
  { page: 'committees', path: '/committees', icon: 'committees', label: 'nav.committees', group: 'improvement' },

  { page: 'quality-policy', path: '/quality-policy', icon: 'qualityPolicy', label: 'nav.qualityPolicy', group: 'docs' },
  { page: 'documents', path: '/documents', icon: 'documents', label: 'nav.documents', group: 'docs' },
  { page: 'records', path: '/records', icon: 'records', label: 'nav.records', group: 'docs' },

  { page: 'registers', path: '/registers', icon: 'register', label: 'nav.registers', group: 'registers', permission: 'registers.view' },
  { page: 'reg-external-documents', path: '/registers/external-documents', icon: 'register', label: 'nav.reg.externalDocuments', group: 'registers', permission: 'registers.view' },
  { page: 'reg-hazardous-materials', path: '/registers/hazardous-materials', icon: 'register', label: 'nav.reg.hazardousMaterials', group: 'registers', permission: 'registers.view' },
  { page: 'reg-waste-management', path: '/registers/waste-management', icon: 'register', label: 'nav.reg.wasteManagement', group: 'registers', permission: 'registers.view' },
  { page: 'reg-biosafety-risk-assessments', path: '/registers/biosafety-risk-assessments', icon: 'register', label: 'nav.reg.biosafetyRiskAssessments', group: 'registers', permission: 'registers.view' },
  { page: 'reg-continuity-plans', path: '/registers/continuity-plans', icon: 'register', label: 'nav.reg.continuityPlans', group: 'registers', permission: 'registers.view' },
  { page: 'reg-purchase-quality-reviews', path: '/registers/purchase-quality-reviews', icon: 'register', label: 'nav.reg.purchaseQualityReviews', group: 'registers', permission: 'registers.view' },
  { page: 'reg-reagent-lot-acceptance', path: '/registers/reagent-lot-acceptance', icon: 'register', label: 'nav.reg.reagentLotAcceptance', group: 'registers', permission: 'registers.view' },
  { page: 'reg-referral-laboratories', path: '/registers/referral-laboratories', icon: 'register', label: 'nav.reg.referralLaboratories', group: 'registers', permission: 'registers.view' },
  { page: 'reg-service-agreements', path: '/registers/service-agreements', icon: 'register', label: 'nav.reg.serviceAgreements', group: 'registers', permission: 'registers.view' },
  { page: 'reg-opportunities', path: '/registers/opportunities', icon: 'register', label: 'nav.reg.opportunities', group: 'registers', permission: 'registers.view' },
  { page: 'reg-lis-validations', path: '/registers/lis-validations', icon: 'register', label: 'nav.reg.lisValidations', group: 'registers', permission: 'registers.view' },
  { page: 'reg-interface-verifications', path: '/registers/interface-verifications', icon: 'register', label: 'nav.reg.interfaceVerifications', group: 'registers', permission: 'registers.view' },
  { page: 'reg-oot-impact-assessments', path: '/registers/oot-impact-assessments', icon: 'register', label: 'nav.reg.ootImpactAssessments', group: 'registers', permission: 'registers.view' },
  { page: 'reg-qc-exceptions', path: '/registers/qc-exceptions', icon: 'register', label: 'nav.reg.qcExceptions', group: 'registers', permission: 'registers.view' },
  { page: 'reg-alternative-assessments', path: '/registers/alternative-assessments', icon: 'register', label: 'nav.reg.alternativeAssessments', group: 'registers', permission: 'registers.view' },
  { page: 'reg-traceability-chains', path: '/registers/traceability-chains', icon: 'register', label: 'nav.reg.traceabilityChains', group: 'registers', permission: 'registers.view' },
  { page: 'reg-performance-appraisals', path: '/registers/performance-appraisals', icon: 'register', label: 'nav.reg.performanceAppraisals', group: 'registers', permission: 'confidential-registers.view' },
  { page: 'reg-staffing-plans', path: '/registers/staffing-plans', icon: 'register', label: 'nav.reg.staffingPlans', group: 'registers', permission: 'confidential-registers.view' },
  { page: 'reg-budget-reviews', path: '/registers/budget-reviews', icon: 'register', label: 'nav.reg.budgetReviews', group: 'registers', permission: 'confidential-registers.view' },

  { page: 'patient-safety', path: '/patient-safety', icon: 'patientSafety', label: 'nav.patientSafety', group: 'clinical' },
  { page: 'infection-control', path: '/infection-control', icon: 'infectionControl', label: 'nav.infectionControl', group: 'clinical' },
  { page: 'observation-audits', path: '/observation-audits', icon: 'observationAudits', label: 'nav.observationAudits', group: 'clinical', permission: 'observation-audits.view' },
  { page: 'mortality-review', path: '/mortality-review', icon: 'mortalityReview', label: 'nav.mortalityReview', group: 'clinical' },
  { page: 'credentialing', path: '/credentialing', icon: 'credentialing', label: 'nav.credentialing', group: 'clinical' },
  { page: 'eoc', path: '/eoc', icon: 'eoc', label: 'nav.eoc', group: 'clinical' },

  { page: 'risks', path: '/risks', icon: 'risks', label: 'nav.risks', group: 'risk' },
  { page: 'fmea', path: '/fmea', icon: 'fmea', label: 'nav.fmea', group: 'risk' },
  { page: 'standards', path: '/standards', icon: 'accreditation', label: 'nav.accreditation', group: 'risk' },
  { page: 'conflicts', path: '/conflicts', icon: 'coi', label: 'nav.coi', group: 'risk' },
  { page: 'org-context', path: '/org-context', icon: 'context', label: 'nav.ctx', group: 'risk' },

  { page: 'equipment', path: '/equipment', icon: 'equipment', label: 'nav.equipment', group: 'resources' },
  { page: 'reference-standards', path: '/reference-standards', icon: 'standards', label: 'nav.standards', group: 'resources' },
  { page: 'monitoring', path: '/monitoring', icon: 'environment', label: 'nav.env', group: 'resources' },
  { page: 'suppliers', path: '/suppliers', icon: 'suppliers', label: 'nav.suppliers', group: 'resources' },

  { page: 'competencies', path: '/competencies', icon: 'competencies', label: 'nav.competency', group: 'people' },
  { page: 'authorizations', path: '/authorizations', icon: 'authorizations', label: 'nav.authz', group: 'people' },
  { page: 'training', path: '/training', icon: 'training', label: 'nav.training', group: 'people' },
  { page: 'training-catalogue', path: '/training-catalogue', icon: 'trainingCatalogue', label: 'nav.trainingCatalogue', group: 'people' },

  { page: 'qc', path: '/qc', icon: 'qc', label: 'nav.qc', group: 'analytical' },
  { page: 'validation-studies', path: '/validation-studies', icon: 'validation', label: 'nav.validation', group: 'analytical' },
  { page: 'method-comparisons', path: '/method-comparisons', icon: 'methodcomp', label: 'nav.mc', group: 'analytical' },
  { page: 'precision-studies', path: '/precision-studies', icon: 'precision', label: 'nav.prc', group: 'analytical' },
  { page: 'linearity-studies', path: '/linearity-studies', icon: 'linearity', label: 'nav.lin', group: 'analytical' },
  { page: 'detection-limits', path: '/detection-limits', icon: 'detection', label: 'nav.dl', group: 'analytical' },
  { page: 'reference-intervals', path: '/reference-intervals', icon: 'refinterval', label: 'nav.ri', group: 'analytical' },
  { page: 'sigma-metrics', path: '/sigma-metrics', icon: 'sigma', label: 'nav.sig', group: 'analytical' },
  { page: 'outlier-screenings', path: '/outlier-screenings', icon: 'outlier', label: 'nav.out', group: 'analytical' },
  { page: 'carryover-studies', path: '/carryover-studies', icon: 'carryover', label: 'nav.car', group: 'analytical' },
  { page: 'lot-comparisons', path: '/lot-comparisons', icon: 'lotcompare', label: 'nav.lot', group: 'analytical' },
  { page: 'interference-studies', path: '/interference-studies', icon: 'interference', label: 'nav.inf', group: 'analytical' },
  { page: 'instrument-comparabilities', path: '/instrument-comparabilities', icon: 'instrumentcompare', label: 'nav.icp', group: 'analytical' },
  { page: 'uncertainty', path: '/uncertainty', icon: 'uncertainty', label: 'nav.mu', group: 'analytical' },
  { page: 'pt-plans', path: '/pt-plans', icon: 'ptplan', label: 'nav.ptp', group: 'analytical' },
  { page: 'proficiency-tests', path: '/proficiency-tests', icon: 'pt', label: 'nav.pt', group: 'analytical' },

  { page: 'security-settings', path: '/settings/security', icon: 'security', label: 'nav.security', group: 'admin' },
  { page: 'integration', path: '/integration', icon: 'integration', label: 'nav.integration', group: 'admin', permission: 'integration.view' },
  { page: 'reference-data', path: '/reference-data', icon: 'reference', label: 'nav.reference', group: 'admin' },
  { page: 'notification-rules', path: '/notification-rules', icon: 'rules', label: 'nav.notificationRules', group: 'admin', permission: 'notifications.manage' },
  { page: 'mail-management', path: '/mail-management', icon: 'mail', label: 'nav.mailManagement', group: 'admin', permission: 'notifications.manage' },
  { page: 'compliance', path: '/compliance', icon: 'compliance', label: 'nav.compliance', group: 'admin', permission: 'compliance.view' },
  { page: 'users', path: '/users', icon: 'users', label: 'nav.users', group: 'admin', permission: 'users.view' },
  { page: 'roles', path: '/roles', icon: 'accessReview', label: 'nav.roles', group: 'admin', permission: 'roles.view' },
  { page: 'access-reviews', path: '/access-reviews', icon: 'accessReview', label: 'nav.accessReviews', group: 'admin', permission: 'access-reviews.view' },
];
