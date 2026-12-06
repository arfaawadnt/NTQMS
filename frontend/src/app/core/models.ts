// API contracts mirrored from NT.QAMS.Contracts (kept intentionally thin, strongly typed).

/** Authentication result returned by POST /api/auth/login. */
export interface AuthResponse {
  accessToken: string;
  expiresAtUtc: string;
  role: string;
  displayName: string;
  tenantId: string | null;
  mfaRequired: boolean;
  /** Privileged user of an MFA-enforcing tenant who must enrol before full access (F-04). */
  mfaEnrollmentRequired?: boolean;
}

/** Nonconformance source classifications accepted by the backend. */
export const NC_SOURCE_TYPES = ['Internal', 'Complaint', 'Audit', 'Supplier', 'ProficiencyTest'] as const;
export type NcSourceType = (typeof NC_SOURCE_TYPES)[number];

/** Quality-event classification (F-11): plain NC, deviation, out-of-spec, out-of-trend. */
export const QUALITY_EVENT_TYPES = ['Nonconformity', 'Deviation', 'OutOfSpecification', 'OutOfTrend'] as const;
export type QualityEventType = (typeof QUALITY_EVENT_TYPES)[number];

/** CAPA action types accepted by the backend. */
export const CAPA_ACTION_TYPES = ['Corrective', 'Preventive'] as const;
export type CapaActionType = (typeof CAPA_ACTION_TYPES)[number];

/** Root-cause-analysis methods accepted by the backend. */
export const RCA_METHODS = ['FiveWhys', 'Fishbone', 'Other'] as const;
export type RcaMethod = (typeof RCA_METHODS)[number];

/** Assignable tenant roles (platform-admin is not a tenant role). */
export const TENANT_ROLES = ['TenantAdmin', 'QualityManager', 'DepartmentHead', 'Analyst', 'ExternalAuditor'] as const;
export type TenantRole = (typeof TENANT_ROLES)[number];

export interface NcListItem {
  id: string;
  ncRef: string;
  title: string;
  status: string;
  severity: number;
  rpn: number;
  sourceType: string;
  createdAtUtc: string;
  eventType: string;
  branchId: string | null;
  departmentId: string | null;
}

export interface CapaAction {
  id: string;
  type: string;
  details: string;
  ownerId: string;
  dueDate: string;
  status: string;
  completedAtUtc: string | null;
}

export interface RcaRecord {
  id: string;
  method: string;
  analysis: string;
  investigatorId: string;
}

export interface NcDetail {
  id: string;
  ncRef: string;
  title: string;
  description: string;
  status: string;
  severity: number;
  likelihood: number;
  rpn: number;
  sourceType: string;
  eventType: string;
  raisedBy: string;
  assignedTo: string | null;
  rejectionReason: string | null;
  createdAtUtc: string;
  capaActions: CapaAction[];
  rcaRecords: RcaRecord[];
}

/** Request payload for raising a nonconformance. */
export interface RaiseNcRequest {
  title: string;
  description: string;
  severity: number;
  likelihood: number;
  sourceType: NcSourceType;
  branchId: string | null;
  departmentId: string | null;
  eventType: QualityEventType;
}

export interface TriageNcRequest { assigneeId: string; }
export interface RejectNcRequest { reason: string; }
export interface RecordRcaRequest { method: RcaMethod; analysis: string; }
export interface PlanCapaActionRequest { type: CapaActionType; details: string; ownerId: string; dueDate: string; }
export interface VerifyNcRequest { passed: boolean; password: string; pin: string; }
export interface ConfirmEffectivenessRequest { effective: boolean; password: string; pin: string; }
export interface ReopenNcRequest { reason: string; password: string; pin: string; }

// ── Incident & Occurrence Reporting (HQMS M02) ───────────────────────────────

/** Hospital event taxonomy accepted by the backend. */
export const INCIDENT_CATEGORIES =
  ['Medication', 'Fall', 'Procedural', 'Transfusion', 'Device', 'Laboratory', 'Security', 'Documentation', 'Other'] as const;
export type IncidentCategory = (typeof INCIDENT_CATEGORIES)[number];

/** Degree-of-harm scale, ordered least → most severe. */
export const HARM_GRADES = ['NearMiss', 'NoHarm', 'Minor', 'Moderate', 'Severe', 'Death'] as const;
export type HarmGrade = (typeof HARM_GRADES)[number];

/** How the report entered the system. */
export const INTAKE_CHANNELS = ['Web', 'Mobile', 'Kiosk', 'Phone', 'Paper'] as const;
export type IntakeChannel = (typeof INTAKE_CHANNELS)[number];

/** Fishbone axis for a contributing factor. */
export const CONTRIBUTING_FACTOR_CATEGORIES =
  ['People', 'Process', 'Equipment', 'Environment', 'Materials', 'Management', 'Other'] as const;
export type ContributingFactorCategory = (typeof CONTRIBUTING_FACTOR_CATEGORIES)[number];

/** Incident lifecycle states, in workflow order. */
export const INCIDENT_STATUSES =
  ['Reported', 'Triaged', 'UnderInvestigation', 'PendingReview', 'Closed', 'Rejected'] as const;

export interface IncidentListItem {
  id: string;
  incidentRef: string;
  title: string;
  status: string;
  category: string;
  harmGrade: string;
  isSentinel: boolean;
  isAnonymous: boolean;
  occurredAtUtc: string;
  createdAtUtc: string;
  branchId: string | null;
  departmentId: string | null;
}

export interface IncidentContributingFactor {
  id: string;
  category: string;
  description: string;
}

export interface IncidentTimelineEntry {
  id: string;
  occurredAtUtc: string;
  note: string;
  recordedBy: string;
}

export interface IncidentDetail {
  id: string;
  incidentRef: string;
  title: string;
  description: string;
  status: string;
  category: string;
  location: string | null;
  harmGrade: string;
  channel: string;
  isSentinel: boolean;
  sentinelDeclaredAtUtc: string | null;
  isAnonymous: boolean;
  reportedBy: string | null;
  assignedTo: string | null;
  investigatorId: string | null;
  investigationSummary: string | null;
  rejectionReason: string | null;
  closureSummary: string | null;
  correctiveActionNcId: string | null;
  occurredAtUtc: string;
  createdAtUtc: string;
  contributingFactors: IncidentContributingFactor[];
  timeline: IncidentTimelineEntry[];
}

export interface ReportIncidentRequest {
  title: string;
  description: string;
  category: IncidentCategory;
  harmGrade: HarmGrade;
  channel: IntakeChannel;
  occurredAtUtc: string;
  location: string | null;
  branchId: string | null;
  departmentId: string | null;
}

/** Same shape as a report, submitted with identity suppressed. */
export type ReportAnonymousIncidentRequest = ReportIncidentRequest;

/** One-time follow-up reference returned for an anonymous report (shown once). */
export interface AnonymousIncidentReceipt { id: string; incidentRef: string; followUpReference: string; }

export interface TriageIncidentRequest { assigneeId: string; category: IncidentCategory; }
export interface RejectIncidentRequest { reason: string; }
export interface StartInvestigationRequest { investigatorId: string; }
export interface AddContributingFactorRequest { category: ContributingFactorCategory; description: string; }
export interface AddTimelineEntryRequest { occurredAtUtc: string; note: string; }
export interface RecordInvestigationSummaryRequest { summary: string; }
export interface CloseIncidentRequest { closureSummary: string; password: string; pin: string; }
export interface DeclareSentinelRequest { password: string; pin: string; }
export interface IncidentTracking { incidentRef: string; status: string; isSentinel: boolean; }

// ── Quality Indicators & KPIs (HQMS M06) ─────────────────────────────────────

export const INDICATOR_FREQUENCIES = ['Weekly', 'Monthly', 'Quarterly', 'Annually'] as const;
export type IndicatorFrequency = (typeof INDICATOR_FREQUENCIES)[number];

export const INDICATOR_DIRECTIONS = ['HigherIsBetter', 'LowerIsBetter'] as const;
export type IndicatorDirection = (typeof INDICATOR_DIRECTIONS)[number];

export const INDICATOR_STATUSES = ['Active', 'Retired'] as const;

export interface IndicatorListItem {
  id: string;
  indicatorRef: string;
  code: string;
  name: string;
  unit: string;
  frequency: string;
  direction: string;
  status: string;
  target: number | null;
  latestValue: number | null;
  latestStatus: string | null;
  latestPeriod: string | null;
}

export interface IndicatorMeasurement {
  id: string;
  period: string;
  numerator: number;
  denominator: number;
  value: number;
  status: string;
  enteredBy: string;
  recordedAtUtc: string;
  note: string | null;
}

export interface IndicatorDetail {
  id: string;
  indicatorRef: string;
  code: string;
  name: string;
  description: string | null;
  numerator: string;
  denominator: string;
  inclusions: string | null;
  exclusions: string | null;
  dataSource: string | null;
  unit: string;
  rateFactor: number;
  frequency: string;
  direction: string;
  status: string;
  target: number | null;
  warningThreshold: number | null;
  actionThreshold: number | null;
  measurements: IndicatorMeasurement[];
}

export interface DefineIndicatorRequest {
  code: string;
  name: string;
  description: string | null;
  numerator: string;
  denominator: string;
  unit: string;
  rateFactor: number;
  frequency: IndicatorFrequency;
  direction: IndicatorDirection;
  inclusions: string | null;
  exclusions: string | null;
  dataSource: string | null;
}

export type UpdateIndicatorDefinitionRequest = Omit<DefineIndicatorRequest, 'code'>;

export interface SetIndicatorTargetsRequest {
  target: number | null;
  warningThreshold: number | null;
  actionThreshold: number | null;
}

export interface RecordMeasurementRequest {
  period: string;
  numerator: number;
  denominator: number;
  note: string | null;
}

export interface SpcPoint {
  period: string;
  value: number;
  specialCause: boolean;
  rules: string[];
}

export interface IndicatorControlChart {
  indicatorId: string;
  code: string;
  unit: string;
  hasLimits: boolean;
  mean: number;
  stdDev: number;
  ucl: number;
  lcl: number;
  upper2Sigma: number;
  lower2Sigma: number;
  upper1Sigma: number;
  lower1Sigma: number;
  target: number | null;
  warningThreshold: number | null;
  actionThreshold: number | null;
  points: SpcPoint[];
}

// ── Accreditation & Standards Compliance (HQMS M07) ──────────────────────────

export const ACCREDITATION_FRAMEWORKS = ['GAHAR', 'JCI', 'ISO9001', 'ISO15189', 'Other'] as const;
export type AccreditationFramework = (typeof ACCREDITATION_FRAMEWORKS)[number];

export const COMPLIANCE_STATUSES =
  ['NotAssessed', 'Compliant', 'PartiallyCompliant', 'NonCompliant', 'NotApplicable'] as const;
export type ComplianceStatus = (typeof COMPLIANCE_STATUSES)[number];

export const EVIDENCE_SOURCE_TYPES =
  ['Document', 'Incident', 'Nonconformance', 'Audit', 'Indicator', 'Training', 'Committee', 'Other'] as const;
export type EvidenceSourceType = (typeof EVIDENCE_SOURCE_TYPES)[number];

export interface StandardSetListItem {
  id: string;
  framework: string;
  name: string;
  version: string;
  status: string;
  elementCount: number;
  compliancePercent: number;
}

export interface StandardElement {
  id: string;
  chapterCode: string;
  chapterTitle: string;
  standardCode: string;
  elementCode: string;
  text: string;
  weight: number;
  complianceStatus: string;
  assessmentNote: string | null;
  assessedBy: string | null;
  assessedAtUtc: string | null;
  evidenceCount: number;
}

export interface StandardSetDetail {
  id: string;
  framework: string;
  name: string;
  version: string;
  status: string;
  elements: StandardElement[];
}

export interface EvidenceLink {
  id: string;
  elementId: string;
  sourceType: string;
  sourceId: string;
  sourceRef: string;
  description: string | null;
  linkedBy: string;
  linkedAtUtc: string;
}

export interface ReadinessScore {
  chapterCode: string;
  chapterTitle: string;
  elementCount: number;
  applicableCount: number;
  compliantCount: number;
  partialCount: number;
  nonCompliantCount: number;
  notAssessedCount: number;
  notApplicableCount: number;
  compliancePercent: number;
}

export interface ReadinessDashboard {
  standardSetId: string;
  framework: string;
  name: string;
  version: string;
  status: string;
  overall: ReadinessScore;
  chapters: ReadinessScore[];
}

export interface GapItem {
  elementId: string;
  chapterCode: string;
  standardCode: string;
  elementCode: string;
  text: string;
  weight: number;
  complianceStatus: string;
  evidenceCount: number;
  reason: string;
}

export interface DefineStandardSetRequest { framework: AccreditationFramework; name: string; version: string; }
export interface AddStandardElementRequest {
  chapterCode: string; chapterTitle: string; standardCode: string; elementCode: string; text: string; weight: number;
}
export interface AssessElementRequest { status: ComplianceStatus; note: string | null; }
export interface LinkEvidenceRequest {
  elementId: string; sourceType: EvidenceSourceType; sourceId: string; sourceRef: string; description: string | null;
}

// ── Audit Programme & Annual Plan (HQMS M05) ─────────────────────────────────

export const PLANNED_AUDIT_PRIORITIES = ['Low', 'Medium', 'High'] as const;
export type PlannedAuditPriority = (typeof PLANNED_AUDIT_PRIORITIES)[number];

export const AUDIT_PROGRAM_STATUSES = ['Draft', 'Active', 'Closed'] as const;

export interface PlannedAudit {
  id: string;
  scopeArea: string;
  departmentId: string | null;
  standardChapter: string | null;
  priority: string;
  plannedQuarter: number;
  status: string;
  scheduledAuditId: string | null;
  completedOn: string | null;
}

export interface AuditProgramCoverage {
  planned: number;
  scheduled: number;
  completed: number;
  coveragePercent: number;
  scheduledPercent: number;
}

export interface AuditProgramListItem {
  id: string;
  year: number;
  title: string;
  status: string;
  plannedCount: number;
  coveragePercent: number;
}

export interface AuditProgramDetail {
  id: string;
  year: number;
  title: string;
  status: string;
  coverage: AuditProgramCoverage;
  plan: PlannedAudit[];
}

export interface CreateAuditProgramRequest { year: number; title: string; }
export interface AddPlannedAuditRequest {
  scopeArea: string; departmentId: string | null; standardChapter: string | null;
  priority: PlannedAuditPriority; plannedQuarter: number;
}
export interface LinkScheduledAuditRequest { auditId: string; }
export interface CompletePlannedAuditRequest { completedOn: string; }

// ── FMEA / HFMEA (HQMS M04) ──────────────────────────────────────────────────

export const FMEA_TYPES = ['Fmea', 'Hfmea'] as const;
export type FmeaType = (typeof FMEA_TYPES)[number];

export const FMEA_STATUSES = ['Draft', 'Active', 'Closed'] as const;

export interface FailureMode {
  id: string;
  processStep: string;
  failureMode: string;
  effect: string;
  cause: string;
  severity: number;
  occurrence: number;
  detection: number;
  rpn: number;
  recommendedAction: string | null;
  actionOwnerId: string | null;
  residualSeverity: number | null;
  residualOccurrence: number | null;
  residualDetection: number | null;
  residualRpn: number | null;
  status: string;
}

export interface FmeaListItem {
  id: string;
  fmeaRef: string;
  title: string;
  processName: string;
  type: string;
  status: string;
  failureModeCount: number;
  highRpnCount: number;
  maxRpn: number;
}

export interface FmeaDetail {
  id: string;
  fmeaRef: string;
  title: string;
  processName: string;
  type: string;
  status: string;
  branchId: string | null;
  departmentId: string | null;
  highRpnThreshold: number;
  failureModes: FailureMode[];
}

export interface CreateFmeaRequest { title: string; processName: string; type: FmeaType; branchId: string | null; departmentId: string | null; }
export interface AddFailureModeRequest {
  processStep: string; failureMode: string; effect: string; cause: string;
  severity: number; occurrence: number; detection: number;
}
export interface RecommendActionRequest { action: string; ownerId: string | null; }
export interface RecordResidualRequest { severity: number; occurrence: number; detection: number; }

// ── Committees & Governance (HQMS M17) ───────────────────────────────────────

export const COMMITTEE_FREQUENCIES = ['Weekly', 'Monthly', 'Quarterly', 'Biannual', 'Annual', 'AdHoc'] as const;
export type CommitteeFrequency = (typeof COMMITTEE_FREQUENCIES)[number];

export interface CommitteeMember { id: string; userId: string; roleTitle: string; }

export interface CommitteeListItem {
  id: string; name: string; frequency: string; quorumSize: number; status: string; memberCount: number;
}

export interface CommitteeDetail {
  id: string; name: string; termsOfReference: string; frequency: string; quorumSize: number; status: string;
  members: CommitteeMember[];
}

export interface MeetingListItem {
  id: string; committeeId: string; meetingRef: string; scheduledAtUtc: string; status: string;
  presentCount: number; openDecisions: number;
}

export interface AgendaItem { id: string; title: string; detail: string | null; sourceRef: string | null; carriedForward: boolean; }
export interface MeetingAttendance { id: string; userId: string; present: boolean; }
export interface MeetingDecision { id: string; description: string; ownerId: string | null; dueDate: string | null; status: string; closureNote: string | null; }

export interface MeetingDetail {
  id: string; committeeId: string; meetingRef: string; scheduledAtUtc: string; status: string;
  minutes: string | null; minutesApprovedBy: string | null; presentCount: number;
  agenda: AgendaItem[]; attendance: MeetingAttendance[]; decisions: MeetingDecision[];
}

export interface OpenAction {
  meetingId: string; meetingRef: string; decisionId: string; description: string; ownerId: string | null; dueDate: string | null;
}

export interface CreateCommitteeRequest { name: string; termsOfReference: string; frequency: CommitteeFrequency; quorumSize: number; }
export interface AddCommitteeMemberRequest { userId: string; roleTitle: string; }
export interface ScheduleMeetingRequest { committeeId: string; scheduledAtUtc: string; }
export interface AddAgendaItemRequest { title: string; detail: string | null; sourceRef: string | null; carriedForward: boolean; }
export interface RecordAttendanceRequest { userId: string; present: boolean; }
export interface AddMeetingDecisionRequest { description: string; ownerId: string | null; dueDate: string | null; }
export interface RecordMinutesRequest { minutes: string; }

// ── Patient Satisfaction Surveys (HQMS M11) ──────────────────────────────────

export const SURVEY_STATUSES = ['Draft', 'Open', 'Closed'] as const;

export interface SurveyQuestion { id: string; text: string; domain: string; displayOrder: number; }

export interface SurveyListItem {
  id: string; title: string; status: string; questionCount: number; responseCount: number; overallScore: number | null;
}

export interface SurveyDetail {
  id: string; title: string; description: string | null; status: string; questions: SurveyQuestion[];
}

export interface QuestionScore { questionId: string; text: string; domain: string; meanScore: number; answers: number; }
export interface DomainScore { domain: string; meanScore: number; answers: number; }
export interface DepartmentScore { departmentId: string | null; meanScore: number; responses: number; }

export interface SurveyResults {
  surveyId: string; title: string; status: string; responseCount: number; overallScore: number | null;
  byQuestion: QuestionScore[]; byDomain: DomainScore[]; byDepartment: DepartmentScore[];
}

export interface CreateSurveyRequest { title: string; description: string | null; }
export interface AddSurveyQuestionRequest { text: string; domain: string; }
export interface SurveyAnswerInput { questionId: string; score: number; }
export interface SubmitSurveyResponseRequest { departmentId: string | null; serviceLine: string | null; answers: SurveyAnswerInput[]; }

// ── Integration & Interoperability (HQMS M24) ────────────────────────────────

export const INTERFACE_SYSTEMS = ['His', 'Lis', 'Pharmacy', 'Hr', 'Other'] as const;
export type InterfaceSystem = (typeof INTERFACE_SYSTEMS)[number];

export const INTERFACE_PROTOCOLS = ['Hl7V2', 'FhirR4', 'FileExtract', 'DbExtract'] as const;
export type InterfaceProtocol = (typeof INTERFACE_PROTOCOLS)[number];

export interface EndpointListItem {
  id: string; name: string; system: string; protocol: string; status: string; healthy: boolean;
  lastMessageAtUtc: string | null; lastErrorAtUtc: string | null; consecutiveFailures: number;
  received: number; processed: number; failed: number;
}

export interface IntegrationMessage {
  id: string; endpointId: string; dedupKey: string; messageType: string; status: string;
  errorDetail: string | null; receivedAtUtc: string; processedAtUtc: string | null;
}

export interface PatientCensus {
  activeStays: number; patientDaysWindow: number; asOfUtc: string; fromUtc: string;
}

export interface RegisterEndpointRequest { name: string; system: InterfaceSystem; protocol: InterfaceProtocol; }

// ── Patient Safety (HQMS M08) ────────────────────────────────────────────────

export const SAFETY_EVENT_TYPES = ['Fall', 'PressureInjury'] as const;
export type SafetyEventType = (typeof SAFETY_EVENT_TYPES)[number];
export const HARM_LEVELS = ['None', 'Minor', 'Moderate', 'Severe', 'Death'] as const;
export type HarmLevel = (typeof HARM_LEVELS)[number];
export const INJURY_ORIGINS = ['PresentOnAdmission', 'HospitalAcquired'] as const;
export type InjuryOrigin = (typeof INJURY_ORIGINS)[number];
export const PRESSURE_INJURY_STAGES = ['Stage1', 'Stage2', 'Stage3', 'Stage4', 'Unstageable', 'DeepTissueInjury'] as const;
export type PressureInjuryStage = (typeof PRESSURE_INJURY_STAGES)[number];
export const SAFETY_EVENT_STATUSES = ['Reported', 'Reviewed', 'Closed'] as const;

export interface SafetyEventListItem {
  id: string; eventRef: string; type: string; patientRef: string; unit: string; occurredAtUtc: string;
  harmLevel: string; origin: string; stage: string | null; status: string;
}

export interface SafetyEventDetail {
  id: string; eventRef: string; type: string; patientRef: string; unit: string; departmentId: string | null;
  occurredAtUtc: string; harmLevel: string; origin: string; stage: string | null; description: string;
  status: string; reviewedBy: string | null; reviewNotes: string | null; reviewedAtUtc: string | null;
}

export interface SafetyRate { type: string; eventCount: number; patientDays: number; ratePer1000: number | null; }
export interface SafetyRates {
  fromUtc: string; toUtc: string; patientDays: number;
  falls: SafetyRate; pressureInjuries: SafetyRate;
  hospitalAcquiredPressureInjuries: number; hapiRatePer1000: number | null;
}

export interface ReportFallRequest {
  patientRef: string; unit: string; occurredAtUtc: string; harm: HarmLevel; description: string; departmentId: string | null;
}
export interface ReportPressureInjuryRequest extends ReportFallRequest { stage: PressureInjuryStage; origin: InjuryOrigin; }
export interface ReviewSafetyEventRequest { notes: string; }

// ── Infection Prevention & Control (HQMS M09) ─────────────────────────────────

export const HAI_TYPES = ['Clabsi', 'Cauti', 'Vap', 'Ssi'] as const;
export type HaiType = (typeof HAI_TYPES)[number];
export const HAI_STATUSES = ['Reported', 'Reviewed', 'Closed'] as const;
export const DEVICE_TYPES = ['CentralLine', 'UrinaryCatheter', 'Ventilator'] as const;
export type DeviceType = (typeof DEVICE_TYPES)[number];
export const DEVICE_STATUSES = ['InPlace', 'Removed'] as const;

export interface HaiCaseListItem {
  id: string; caseRef: string; type: string; patientRef: string; unit: string;
  onsetDateUtc: string; organism: string | null; status: string;
}

export interface HaiCaseDetail {
  id: string; caseRef: string; type: string; patientRef: string; unit: string; departmentId: string | null;
  onsetDateUtc: string; organism: string | null; description: string; status: string;
  reviewedBy: string | null; reviewNotes: string | null; reviewedAtUtc: string | null;
}

export interface DeviceExposureListItem {
  id: string; patientRef: string; unit: string; deviceType: string;
  insertedAtUtc: string; removedAtUtc: string | null; status: string;
}

export interface HaiDeviceRate {
  haiType: string; deviceType: string; deviceDays: number; caseCount: number;
  ratePer1000: number | null; utilizationRatio: number | null;
}
export interface HaiRates {
  fromUtc: string; toUtc: string; patientDays: number;
  clabsi: HaiDeviceRate; cauti: HaiDeviceRate; vap: HaiDeviceRate; ssiCount: number;
}

export interface ReportHaiCaseRequest {
  type: HaiType; patientRef: string; unit: string; onsetDateUtc: string;
  organism: string | null; description: string; departmentId: string | null;
}
export interface ReviewHaiCaseRequest { notes: string; }
export interface RecordDeviceExposureRequest {
  patientRef: string; unit: string; deviceType: DeviceType; insertedAtUtc: string; departmentId: string | null;
}
export interface RemoveDeviceRequest { removedAtUtc: string; }

// ── Training management: catalogue, sessions, effectiveness (HQMS M12) ─────────

export const TRAINING_CATEGORIES = ['Mandatory', 'Clinical', 'Safety', 'Orientation', 'Cme'] as const;
export type TrainingCategory = (typeof TRAINING_CATEGORIES)[number];
export const COURSE_STATUSES = ['Draft', 'Active', 'Retired'] as const;
export const SESSION_STATUSES = ['Scheduled', 'Held', 'Closed', 'Cancelled'] as const;

export interface CourseListItem {
  id: string; courseRef: string; title: string; category: string; durationHours: number;
  validityMonths: number | null; passMark: number; status: string; sessionCount: number;
}
export interface CourseEffectiveness {
  sessionsHeld: number; attendedCount: number; passedCount: number; passRate: number;
  meanPreScore: number | null; meanPostScore: number | null; meanGain: number | null;
}
export interface CourseDetail {
  id: string; courseRef: string; title: string; category: string; description: string; durationHours: number;
  validityMonths: number | null; passMark: number; status: string; effectiveness: CourseEffectiveness;
}
export interface SessionListItem {
  id: string; courseId: string; courseTitle: string; sessionRef: string; scheduledAtUtc: string;
  location: string; trainerName: string; status: string; registeredCount: number; attendedCount: number;
}
export interface SessionAttendanceItem {
  id: string; traineeId: string; attended: boolean; preScore: number | null; postScore: number | null;
  scoreGain: number | null; passed: boolean;
}
export interface SessionDetail {
  id: string; courseId: string; courseTitle: string; sessionRef: string; scheduledAtUtc: string;
  location: string; trainerName: string; status: string; passMark: number; attendance: SessionAttendanceItem[];
}
export interface TrainingComplianceRow {
  courseId: string; courseRef: string; title: string; category: string; sessionsHeld: number;
  distinctTrainees: number; passedTrainees: number; passRate: number; meanPostScore: number | null;
  currentTrainees: number; lapsedTrainees: number;
}

export interface DefineCourseRequest {
  title: string; category: TrainingCategory; description: string; durationHours: number;
  validityMonths: number | null; passMark: number;
}
export type UpdateCourseRequest = DefineCourseRequest;
export interface ScheduleSessionRequest {
  courseId: string; scheduledAtUtc: string; location: string; trainerName: string;
}
export interface RegisterAttendeeRequest { traineeId: string; }
export interface RecordSessionAttendanceRequest {
  traineeId: string; attended: boolean; preScore: number | null; postScore: number | null;
}

// ── Reporting (read models — real data only) ─────────────────────────────────

export interface DashboardKpis {
  openNcs: number;
  overdueCapaActions: number;
  openComplaints: number;
  auditsInProgress: number;
  equipmentOutOfService: number;
  equipmentNeedsCalibration: number;
  highResidualRisks: number;
  overdueTasks: number;
  ptUnsatisfactory: number;
  pendingTrainingAssignments: number;
  suspendedSuppliers: number;
  publishedDocuments: number;
  computedAtUtc: string;
  totals: DashboardKpiTotals;
}

/** The population each dashboard KPI is a subset of, for proportion tiles. */
export interface DashboardKpiTotals {
  nonconformances: number;
  capaActions: number;
  complaints: number;
  audits: number;
  equipmentItems: number;
  risks: number;
  workTasks: number;
  ptEnrollments: number;
  trainingAssignments: number;
  suppliers: number;
  documents: number;
}

export interface KpiHistoryPoint {
  date: string;
  openNcs: number;
  overdueCapaActions: number;
  openComplaints: number;
  equipmentOutOfService: number;
  highResidualRisks: number;
  overdueTasks: number;
}

export interface NcParetoBucket { sourceType: string; count: number; }

export interface SlaCompliance {
  completedTotal: number;
  completedOnTime: number;
  onTimePercent: number;
  openTotal: number;
  openOverdue: number;
  computedAtUtc: string;
}

// ── Quality analytics ────────────────────────────────────────────────────────
// Mirrors NT.QAMS.Contracts.Reporting. A `null` percentage means "no population
// to measure", which the UI must render as an em dash — never as 0%.

export interface CategoryCount { label: string; count: number; }

// ── Page export (PDF / Excel copies of a register view) ─────────────────────

export interface PageExportStat { label: string; value: string; tone: string | null; }

/** The caller's own view of a register: title, filters in force, tiles, grid. */
export interface PageExportRequest {
  title: string;
  filtersSummary: string | null;
  stats: PageExportStat[];
  columns: string[];
  rows: string[][];
}

// ── User manual export (a localized copy of the help catalogue) ─────────────

export interface ManualStepRequest { label: string; detail: string; }
export interface ManualTopicRequest {
  route: string;
  title: string;
  summary: string;
  steps: ManualStepRequest[];
  usage: string[];
}
export interface ManualGroupRequest { title: string; topics: ManualTopicRequest[]; }
/** The manual, already localized to one language, for the server to lay out as a PDF. */
export interface ManualExportRequest { language: string; groups: ManualGroupRequest[]; }

export interface AnalyticsRow {
  reference: string;
  title: string;
  detail: string | null;
  status: string;
}

export interface DocumentControlStats {
  totalActive: number;
  current: number;
  percentCurrent: number | null;
  overdueReviews: number;
  dueWithin30: number;
  due31To60: number;
  due61To90: number;
  acknowledgementsRecorded: number;
  upcomingReviews: AnalyticsRow[];
}

export interface NcCapaStats {
  openNcs: number;
  totalNcs: number;
  overdueCapa: number;
  totalCapa: number;
  capaClosedOnTime: number;
  capaClosedTotal: number;
  capaOnTimePercent: number | null;
  /** Not-overdue rate — the figure the composite score uses. */
  capaOnSchedulePercent: number | null;
  byStatus: CategoryCount[];
  bySource: CategoryCount[];
  byDepartment: CategoryCount[];
  active: AnalyticsRow[];
}

export interface ComplaintsStats {
  open: number;
  total: number;
  resolvedWithinSla: number;
  resolvedTotal: number;
  percentWithinSla: number | null;
  averageResolutionDays: number | null;
  byChannel: CategoryCount[];
  active: AnalyticsRow[];
}

export interface AuditStats {
  completed: number;
  totalPlanned: number;
  planCompletionPercent: number | null;
  majorFindings: number;
  minorFindings: number;
  observations: number;
  recent: AnalyticsRow[];
}

export interface EquipmentStats {
  total: number;
  calibrationCurrent: number;
  calibrationCompliancePercent: number | null;
  outOfService: number;
  availabilityPercent: number | null;
  overdueCalibration: number;
  byStatus: CategoryCount[];
  upcomingCalibrations: AnalyticsRow[];
}

export interface CompetencyStats {
  authorized: number;
  total: number;
  percentCompetent: number | null;
  expiringWithin90: number;
  revoked: number;
  pendingTraining: number;
  recent: AnalyticsRow[];
}

export interface PtStats {
  satisfactory: number;
  questionable: number;
  unsatisfactory: number;
  pending: number;
  total: number;
  satisfactionRatePercent: number | null;
  recent: AnalyticsRow[];
}

export interface SupplierStats {
  approved: number;
  total: number;
  approvedPercent: number | null;
  suspended: number;
  averageEvaluationScore: number | null;
  recent: AnalyticsRow[];
}

export interface RiskMatrixCell { likelihood: number; impact: number; count: number; }

export interface RiskStats {
  highOrExtreme: number;
  total: number;
  highMitigated: number;
  highMitigatedPercent: number | null;
  overdueTreatments: number;
  matrix: RiskMatrixCell[];
  top: AnalyticsRow[];
}

export interface QualityHealthComponent {
  category: string;
  weight: number;
  achievedScore: number | null;
  contributed: boolean;
  excludedReason: string | null;
}

export interface QualityHealthScore {
  score: number | null;
  components: QualityHealthComponent[];
  contributingCategories: number;
  totalCategories: number;
}

export interface QualityAnalyticsScope {
  branchId: string | null;
  departmentId: string | null;
  filterApplied: boolean;
  /** Sections a branch/department filter could not narrow (no attribution on the record). */
  unscopedSections: string[];
  /** Sections omitted because the caller lacks the module's view permission. */
  hiddenSections: string[];
}

export interface QualityAnalytics {
  health: QualityHealthScore;
  documentControl: DocumentControlStats | null;
  ncCapa: NcCapaStats | null;
  complaints: ComplaintsStats | null;
  audits: AuditStats | null;
  equipment: EquipmentStats | null;
  competency: CompetencyStats | null;
  proficiencyTesting: PtStats | null;
  suppliers: SupplierStats | null;
  risk: RiskStats | null;
  scope: QualityAnalyticsScope;
  computedAtUtc: string;
}

export interface QualityHealthWeight { category: string; weight: number; }
export interface QualityHealthProfile { weights: QualityHealthWeight[]; }

// ── Complaints ───────────────────────────────────────────────────────────────

export const COMPLAINT_CHANNELS = ['Phone', 'Email', 'Portal', 'InPerson', 'Letter'] as const;
export type ComplaintChannel = (typeof COMPLAINT_CHANNELS)[number];

export interface ComplaintListItem {
  id: string;
  complaintRef: string;
  subject: string;
  channel: string;
  status: string;
  confidential: boolean;
  complainantName: string;
  loggedAtUtc: string;
  branchId: string | null;
  departmentId: string | null;
}

export interface ComplaintDetail {
  id: string;
  complaintRef: string;
  channel: string;
  complainantName: string;
  complainantContact: string | null;
  confidential: boolean;
  subject: string;
  description: string;
  status: string;
  loggedAtUtc: string;
  acknowledgedAtUtc: string | null;
  validationVerdict: string | null;
  investigationOutcome: string | null;
  resolution: string | null;
  linkedNcId: string | null;
}

export interface LogComplaintRequest {
  channel: ComplaintChannel;
  complainantName: string;
  complainantContact: string | null;
  confidential: boolean;
  subject: string;
  description: string;
  branchId: string | null;
  departmentId: string | null;
}

export interface ValidateComplaintRequest { justified: boolean; reason: string; }
export interface LogComplaintOutcomeRequest { outcome: string; }
export interface ResolveComplaintRequest { resolution: string; }

export interface NotificationFeedItem {
  id: string;
  eventKey: string;
  subject: string;
  body: string;
  read: boolean;
  emailStatus: string;
  createdAtUtc: string;
}

/** Server identifier envelope returned by create endpoints (e.g. { id }). */
export interface CreatedResource { id: string; }

/** Pagination envelope returned by list endpoints; mirrors the backend PagedResponse (EA finding API-004). */
export interface Paged<T> { items: T[]; total: number; page: number; pageSize: number; hasMore: boolean; }

/** Default page size requested by list screens (matches the API-004 envelope default). */
export const DEFAULT_PAGE_SIZE = 50;

// ── Document Control ─────────────────────────────────────────────────────────

/** Semantic-version bump kinds accepted by the backend for a new document version. */
export const VERSION_BUMPS = ['Minor', 'Major'] as const;
export type VersionBump = (typeof VERSION_BUMPS)[number];

export interface DocumentVersion {
  id: string;
  version: string;
  state: string;
  fileId: string;
  changeSummary: string;
  authorId: string;
  recommendedBy: string | null;
  recommendedAtUtc: string | null;
  approvedBy: string | null;
  approvedAtUtc: string | null;
  rejectionReason: string | null;
}

export interface DocumentListItem {
  id: string;
  code: string;
  title: string;
  category: string;
  status: string;
  publishedVersion: string | null;
  createdAtUtc: string;
}

export interface DocumentDetail {
  id: string;
  code: string;
  title: string;
  category: string;
  status: string;
  createdAtUtc: string;
  versions: DocumentVersion[];
  reviewCycleMonths: number;
  nextReviewDue: string | null;
}

/** Whether the current user has acknowledged the document's current published version. */
export interface MyDocumentAcknowledgement {
  publishedVersion: string | null;
  acknowledged: boolean;
  acknowledgedAtUtc: string | null;
}

export interface DocumentAcknowledgement {
  userId: string;
  userDisplay: string;
  versionLabel: string;
  acknowledgedAtUtc: string;
}

export const DOCUMENT_AUDIENCE_SCOPES = ['AllStaff', 'ByDepartment'] as const;
export type DocumentAudienceScope = (typeof DOCUMENT_AUDIENCE_SCOPES)[number];

export interface ReadAndUnderstand {
  required: boolean;
  scope: string;
  departmentIds: string[];
}

export interface SetReadAndUnderstandRequest {
  required: boolean;
  scope: DocumentAudienceScope;
  departmentIds: string[];
}

export interface AudienceReader {
  userId: string;
  userDisplay: string;
  acknowledged: boolean;
  acknowledgedAtUtc: string | null;
}

export interface DocumentCompliance {
  documentId: string;
  code: string;
  title: string;
  publishedVersion: string | null;
  audienceCount: number;
  acknowledgedCount: number;
  outstandingCount: number;
  compliancePercent: number;
  readers: AudienceReader[];
}

export interface ControlledCopy {
  id: string;
  copyNumber: number;
  versionLabel: string;
  holder: string;
  status: string;
  issuedBy: string;
  issuedAtUtc: string;
  closedAtUtc: string | null;
}

/** Metadata returned after a file is uploaded to object storage. */
export interface FileUploaded {
  id: string;
  fileName: string;
  sha256: string;
  sizeBytes: number;
}

export interface CreateDocumentRequest {
  code: string;
  title: string;
  category: string;
  fileId: string;
  changeSummary: string;
  reviewCycleMonths: number;
}

export interface DraftNewVersionRequest { fileId: string; changeSummary: string; bump: VersionBump; }
export interface RejectVersionRequest { reason: string; }
export interface PublishDocumentRequest { password: string; pin: string; }

// ── User Management ──────────────────────────────────────────────────────────

export interface UserAccount {
  id: string;
  email: string;
  displayName: string;
  role: string;
  isActive: boolean;
  mfaEnabled: boolean;
  roleId: string | null;
  roleName: string | null;
  branchIds: string[];
  departmentIds: string[];
  preferredLanguage: string | null;
  /** Whether an e-signature PIN is on file — the fact only, never the value. */
  pinConfigured: boolean;
}

// ── Roles & privileges ────────────────────────────────────────────────────────

/** One configurable module of the privilege matrix. */
export interface PermissionModule {
  key: string;
  group: string;
  nameKey: string;
  actions: string[];
}

/** The whole permission catalogue, in render order. */
export interface PermissionCatalog {
  modules: PermissionModule[];
  actions: string[];
}

/** A role as listed in the privileges screen. */
export interface RoleSummary {
  id: string;
  name: string;
  description: string | null;
  isSystem: boolean;
  isActive: boolean;
  defaultLanguage: string | null;
  permissionCount: number;
  memberCount: number;
}

/** A role opened for editing: the summary plus its granted keys. */
export interface RoleDetail {
  id: string;
  name: string;
  description: string | null;
  isSystem: boolean;
  isActive: boolean;
  defaultLanguage: string | null;
  permissionKeys: string[];
  memberCount: number;
}

/**
 * The signed-in user's effective privileges: what the UI should offer. The
 * server enforces the same facts independently on every request.
 */
export interface MyPrivileges {
  roleId: string | null;
  roleName: string | null;
  isPlatformAdmin: boolean;
  permissions: string[];
  branchIds: string[];
  departmentIds: string[];
  preferredLanguage: string | null;
  /** Whether an e-signature PIN is on file — the fact only, never the value. */
  pinConfigured: boolean;
}

/** A name written for one client, in up to three languages; English is the fallback. */
export interface MenuLabel {
  en: string | null;
  ar: string | null;
  fr: string | null;
}

/** One page offered to the user in their menu; the SPA resolves route and icon from `page`. */
export interface NavigationMenuItem {
  page: string;
  labelKey: string;
  /** The client's own name for the page; shown instead of `labelKey` when present. */
  label?: MenuLabel | null;
}

/** One module of the user's menu with the pages they are offered in it. */
export interface NavigationMenuGroup {
  key: string;
  /** Null for a module only this client has; such a module always carries a `label`. */
  labelKey: string | null;
  items: NavigationMenuItem[];
  /** The client's own name for the module; shown instead of `labelKey` when present. */
  label?: MenuLabel | null;
}

/**
 * The user's effective menu (`GET /navigation`): their client's menu view, already
 * filtered by the server to the pages their role is offered.
 */
export interface NavigationMenu {
  viewCode: string;
  viewVersion: number;
  groups: NavigationMenuGroup[];
}

/** A menu view as the control plane lists it: its whole arrangement, unfiltered by any role. */
export interface MenuView {
  id: string;
  code: string;
  name: string;
  isSystem: boolean;
  version: number;
  /** Clients on this view; for NT Standard this includes clients never assigned one. */
  assignedClients: number;
  groups: NavigationMenuGroup[];
}

/** One client's menu as the platform's designer opens it, before any role filtering. */
export interface ClientNavigation {
  clientId: string;
  clientName: string;
  viewCode: string;
  viewName: string;
  viewVersion: number;
  /** True when the client has its own arrangement rather than its view as shipped. */
  isCustomized: boolean;
  baseViewVersion: number | null;
  /** Sent back on save so a concurrent change is detected. */
  revision: number;
  changeReason: string | null;
  groups: NavigationMenuGroup[];
  hidden: NavigationMenuItem[];
  /** Pages that may not be left out of a client's menu. */
  alwaysOffered: string[];
}

/** Saves a client's whole menu arrangement, with the reason for the change. */
export interface SaveClientNavigationRequest {
  groups: { key: string; label: MenuLabel | null; items: { page: string; label: MenuLabel | null }[] }[];
  hidden: string[];
  reason: string;
  revision: number;
}

/** Lightweight directory entry for user pickers. */
export interface UserDirectoryEntry { id: string; displayName: string; role: string; }

export interface RegisterUserRequest {
  email: string;
  displayName: string;
  role: TenantRole;
  initialPassword: string;
  roleId?: string | null;
  /** Optional admin-issued signing PIN (4 digits); the user can rotate it later. */
  initialPin?: string | null;
}

export interface SetUserPinRequest { pin: string; }

export interface CreateRoleRequest {
  name: string;
  description: string | null;
  permissionKeys: string[];
  defaultLanguage: string | null;
}

export interface UpdateRoleRequest {
  name: string;
  description: string | null;
  defaultLanguage: string | null;
}

export interface SetRolePermissionsRequest { permissionKeys: string[]; reason: string; }
export interface AssignUserRoleRequest { roleId: string; }
export interface SetUserScopeRequest { branchIds: string[]; departmentIds: string[]; }
export interface SetUserLanguageRequest { language: string | null; }

export interface ChangeUserRoleRequest { role: TenantRole; }
export interface ResetUserPasswordRequest { newPassword: string; }

// ── Platform administration (control plane) ─────────────────────────────────

export interface Tenant {
  id: string;
  identifier: string;
  name: string;
  status: string;
  createdAtUtc: string;
  /** Code and name of the menu view the client is on (NT Standard when none was assigned). */
  menuViewCode: string;
  menuViewName: string;
  /** True when the platform has arranged this client's menu differently from its view. */
  menuCustomized: boolean;
}

/** Provisions a tenant together with its first tenant administrator (atomic). */
export interface ProvisionTenantRequest {
  identifier: string;
  name: string;
  adminEmail: string;
  adminDisplayName: string;
  adminPassword: string;
  /** Menu view the client starts on; omitted = NT Standard. */
  menuViewCode?: string;
}

// ── Audit Management ─────────────────────────────────────────────────────────

export const AUDIT_TYPES = ['Internal', 'ExternalHosted'] as const;
export type AuditType = (typeof AUDIT_TYPES)[number];

export const CHECKLIST_VERDICTS = ['Conform', 'Ofi', 'NonConform'] as const;
export type ChecklistVerdict = (typeof CHECKLIST_VERDICTS)[number];

export const FINDING_GRADES = ['Ofi', 'MinorNc', 'MajorNc'] as const;
export type FindingGrade = (typeof FINDING_GRADES)[number];

export interface ChecklistItem {
  id: string;
  isoClause: string;
  question: string;
  verdict: string;
  evidence: string | null;
}

export interface AuditFinding {
  id: string;
  grade: string;
  description: string;
  ncId: string | null;
}

export interface AuditListItem {
  id: string;
  auditRef: string;
  title: string;
  type: string;
  status: string;
  leadAuditorId: string;
  plannedDate: string;
  createdAtUtc: string;
  branchId: string | null;
  departmentId: string | null;
}

export interface AuditDetail {
  id: string;
  auditRef: string;
  title: string;
  type: string;
  status: string;
  leadAuditorId: string;
  plannedDate: string;
  signedOffBy: string | null;
  signedOffAtUtc: string | null;
  checklist: ChecklistItem[];
  findings: AuditFinding[];
}

export interface ChecklistItemRequest { isoClause: string; question: string; }
export interface ScheduleAuditRequest {
  title: string;
  type: AuditType;
  leadAuditorId: string;
  plannedDate: string;
  checklist: ChecklistItemRequest[];
  branchId: string | null;
  departmentId: string | null;
}
export interface AnswerChecklistItemRequest { verdict: ChecklistVerdict; evidence: string | null; }
export interface RaiseFindingRequest { grade: FindingGrade; description: string; }

// ── Equipment & Calibration ──────────────────────────────────────────────────

export interface CalibrationRecord {
  id: string;
  performedAt: string;
  provider: string;
  result: string;
  certificateFileId: string | null;
}

export interface MaintenanceRecord { id: string; performedAt: string; workDescription: string; certificateFileId: string | null; }

export interface EquipmentListItem {
  id: string;
  code: string;
  name: string;
  serialNumber: string;
  location: string | null;
  status: string;
  nextCalibrationDue: string | null;
  branchId: string | null;
  departmentId: string | null;
}

export interface EquipmentDetail {
  id: string;
  code: string;
  name: string;
  serialNumber: string;
  location: string | null;
  status: string;
  calibrationIntervalDays: number;
  gracePeriodDays: number;
  lastCalibrationAt: string | null;
  nextCalibrationDue: string | null;
  calibrations: CalibrationRecord[];
  maintenance: MaintenanceRecord[];
  intermediateChecks: IntermediateCheck[];
  downtime: DowntimeEvent[];
  safetyNotices: SafetyNotice[];
  availabilityPercent30d: number;
}

// ── Equipment downtime & safety notices (HQMS M14) ────────────────────────────

export const DOWNTIME_CATEGORIES = ['Breakdown', 'AwaitingParts', 'ScheduledMaintenance', 'Other'] as const;
export type DowntimeCategory = (typeof DOWNTIME_CATEGORIES)[number];
export const SAFETY_NOTICE_TYPES = ['Recall', 'FieldSafetyNotice', 'HazardAlert'] as const;
export type SafetyNoticeType = (typeof SAFETY_NOTICE_TYPES)[number];
export const SAFETY_NOTICE_SEVERITIES = ['Low', 'Medium', 'High'] as const;
export type SafetyNoticeSeverity = (typeof SAFETY_NOTICE_SEVERITIES)[number];

export interface DowntimeEvent {
  id: string; startedAtUtc: string; endedAtUtc: string | null; category: string; reason: string;
  isOpen: boolean; durationHours: number;
}
export interface SafetyNotice {
  id: string; type: string; reference: string; issuer: string; severity: string; receivedOn: string;
  requiredActionBy: string | null; status: string; actionNote: string | null; actionedOn: string | null; isOverdue: boolean;
}
export interface OpenSafetyNotice {
  equipmentId: string; equipmentCode: string; equipmentName: string; noticeId: string; type: string;
  reference: string; issuer: string; severity: string; receivedOn: string; requiredActionBy: string | null;
  status: string; isOverdue: boolean;
}
export interface StartDowntimeRequest { startedAtUtc: string; category: DowntimeCategory; reason: string; }
export interface EndDowntimeRequest { endedAtUtc: string; }
export interface LogSafetyNoticeRequest {
  type: SafetyNoticeType; reference: string; issuer: string; severity: SafetyNoticeSeverity;
  receivedOn: string; requiredActionBy: string | null;
}
export interface ActionSafetyNoticeRequest { note: string; on: string; }

export interface IntermediateCheck {
  id: string;
  performedOn: string;
  performedById: string;
  checkType: string;
  passed: boolean;
  referenceStandardId: string | null;
  remarks: string | null;
}

export interface RecordIntermediateCheckRequest {
  performedOn: string;
  checkType: string;
  passed: boolean;
  referenceStandardId: string | null;
  remarks: string | null;
}

// ── Impartiality / COI Register (ISO 17025 §4.1) ────────────────────────────

export const CONFLICT_RISK_LEVELS = ['Low', 'Medium', 'High'] as const;
export const CONFLICT_OUTCOMES = ['Accepted', 'Mitigated', 'Withdrawn'] as const;

export interface ConflictListItem {
  id: string;
  conflictRef: string;
  declarantId: string;
  relatedParty: string;
  declaredOn: string;
  status: string;
  riskLevel: string | null;
  outcome: string | null;
}

export interface ConflictDetail extends ConflictListItem {
  description: string;
  mitigation: string | null;
  assessedBy: string | null;
  closureNote: string | null;
}

// ── Context & Interested Parties (ISO 9001 §4.1/§4.2) ───────────────────────

export interface InterestedParty {
  id: string;
  partyRef: string;
  name: string;
  category: string;
  needsAndExpectations: string;
  relevantRequirements: string | null;
  reviewedOn: string;
  status: string;
}

export interface ContextIssue {
  id: string;
  issueRef: string;
  type: string;
  category: string;
  description: string;
  impact: string;
  linkedRiskId: string | null;
  status: string;
  resolution: string | null;
}

// ── Quality Objectives & Targets (ISO 9001 §6.2 / ISO 17025 §8.2) ───────────

export const OBJECTIVE_DIRECTIONS = ['AtLeast', 'AtMost'] as const;
export type ObjectiveDirection = (typeof OBJECTIVE_DIRECTIONS)[number];

export interface ObjectiveProgress {
  id: string;
  measuredOn: string;
  value: number;
  recordedById: string;
  comment: string | null;
}

export interface QualityPolicy {
  id: string;
  policyRef: string;
  version: number;
  statement: string;
  status: string;
  effectiveDate: string | null;
  approvedById: string | null;
  approvedAtUtc: string | null;
}

export interface QualityObjectiveListItem {
  id: string;
  objectiveRef: string;
  title: string;
  metric: string;
  unit: string;
  targetValue: number;
  direction: string;
  ownerId: string;
  periodStart: string;
  periodEnd: string;
  status: string;
  currentValue: number | null;
  onTarget: boolean | null;
  branchId: string | null;
  departmentId: string | null;
}

export interface QualityObjectiveDetail extends QualityObjectiveListItem {
  description: string | null;
  closureNote: string | null;
  updates: ObjectiveProgress[];
}

export interface DefineQualityObjectiveRequest {
  title: string;
  description: string | null;
  metric: string;
  unit: string;
  targetValue: number;
  direction: ObjectiveDirection;
  ownerId: string;
  periodStart: string;
  periodEnd: string;
  branchId: string | null;
  departmentId: string | null;
}

// ── General Feedback & Satisfaction (ISO 17025 §8.6.2) ──────────────────────

export const FEEDBACK_TYPES = ['Compliment', 'Suggestion', 'Dissatisfaction'] as const;
export type FeedbackType = (typeof FEEDBACK_TYPES)[number];

export interface FeedbackListItem {
  id: string;
  feedbackRef: string;
  source: string;
  channel: string;
  type: string;
  subject: string;
  satisfactionScore: number | null;
  receivedOn: string;
  status: string;
  branchId: string | null;
  departmentId: string | null;
}

export interface FeedbackDetail extends FeedbackListItem {
  details: string;
  loggedBy: string;
  reviewNotes: string | null;
  actionSummary: string | null;
  complaintId: string | null;
}

export interface LogFeedbackRequest {
  source: string;
  channel: string;
  type: FeedbackType;
  subject: string;
  details: string;
  satisfactionScore: number | null;
  receivedOn: string;
  branchId: string | null;
  departmentId: string | null;
}

// ── Periodic Audit-Trail Review (21 CFR Part 11 §11.10(e)) ──────────────────

export interface AuditTrailReview {
  id: string;
  reviewRef: string;
  periodStart: string;
  periodEnd: string;
  status: string;
  reviewedBy: string | null;
  completedAtUtc: string | null;
  eventsReviewed: number | null;
  fieldChangesReviewed: number | null;
  anomaliesFound: boolean | null;
  conclusion: string | null;
}

/** Periodic user-access review / recertification (Part 11 §11.10(d) / Annex 11 §12). */
export interface UserAccessReview {
  id: string;
  reviewRef: string;
  openedOn: string;
  status: string;
  reviewedBy: string | null;
  completedAtUtc: string | null;
  accountsReviewed: number | null;
  changesRequired: boolean | null;
  conclusion: string | null;
}

// ── PT/EQA Annual Plan (ISO 17025 §7.7.2) ───────────────────────────────────

export interface PtPlanItem {
  id: string;
  scheme: string;
  analyte: string;
  provider: string | null;
  plannedCycles: number;
  fulfilledCycles: number;
  lastEnrollmentRef: string | null;
  notes: string | null;
}

export interface PtPlanListItem {
  id: string;
  planRef: string;
  year: number;
  status: string;
  itemCount: number;
  plannedCycles: number;
  fulfilledCycles: number;
}

export interface PtPlanDetail {
  id: string;
  planRef: string;
  year: number;
  status: string;
  approvedBy: string | null;
  approvedAtUtc: string | null;
  closureSummary: string | null;
  items: PtPlanItem[];
}

// ── Environmental & Facility Monitoring (ISO 17025 §6.3) ────────────────────

export interface EnvironmentalReading {
  id: string;
  value: number;
  recordedAtUtc: string;
  recordedById: string;
  inLimit: boolean;
  remark: string | null;
}

export interface MonitoringPointListItem {
  id: string;
  pointRef: string;
  name: string;
  location: string | null;
  parameter: string;
  unit: string;
  lowLimit: number | null;
  highLimit: number | null;
  status: string;
  lastValue: number | null;
  lastRecordedAtUtc: string | null;
  lastInLimit: boolean | null;
  excursionCount: number;
  branchId: string | null;
  departmentId: string | null;
}

export interface MonitoringPointDetail {
  id: string;
  pointRef: string;
  name: string;
  location: string | null;
  parameter: string;
  unit: string;
  lowLimit: number | null;
  highLimit: number | null;
  status: string;
  branchId: string | null;
  departmentId: string | null;
  readings: EnvironmentalReading[];
}

export interface RegisterMonitoringPointRequest {
  name: string;
  location: string | null;
  parameter: string;
  unit: string;
  lowLimit: number | null;
  highLimit: number | null;
  branchId: string | null;
  departmentId: string | null;
}

// ── Bulk import (LIS / analyzer CSV) ────────────────────────────────────────

export interface BulkReject { row: number; reason: string; }
export interface BulkImportResult { imported: number; rejected: BulkReject[]; }

// ── Method Comparison (CLSI EP09) ───────────────────────────────────────────

export interface MeasurementPair {
  id: string;
  referenceValue: number;
  testValue: number;
  sampleId: string | null;
}

export interface MethodComparisonListItem {
  id: string;
  studyRef: string;
  analyte: string;
  referenceMethod: string;
  testMethod: string;
  state: string;
  pairCount: number | null;
  demingSlope: number | null;
  demingIntercept: number | null;
  pearsonR: number | null;
  meanBias: number | null;
}

export interface MethodComparisonDetail {
  id: string;
  studyRef: string;
  analyte: string;
  unit: string;
  referenceMethod: string;
  testMethod: string;
  state: string;
  pairCount: number | null;
  pearsonR: number | null;
  demingSlope: number | null;
  demingIntercept: number | null;
  passingBablokSlope: number | null;
  passingBablokIntercept: number | null;
  meanBias: number | null;
  biasSd: number | null;
  limitOfAgreementLower: number | null;
  limitOfAgreementUpper: number | null;
  meetsRecommendedPower: boolean;
  signedOffBy: string | null;
  signedOffAtUtc: string | null;
  pairs: MeasurementPair[];
}

export interface CreateMethodComparisonRequest {
  analyte: string;
  unit: string;
  referenceMethod: string;
  testMethod: string;
}

// ── Linearity / AMR (CLSI EP06) ─────────────────────────────────────────────

export interface LinearityMeasurement {
  id: string;
  assignedValue: number;
  measuredValue: number;
}

export interface LinearityLevel {
  assignedValue: number;
  replicateCount: number;
  meanMeasured: number;
  fittedValue: number;
  deviationPct: number;
  recoveryPct: number;
  passes: boolean;
}

export interface LinearityListItem {
  id: string;
  studyRef: string;
  analyte: string;
  method: string;
  state: string;
  isLinear: boolean | null;
  amrLow: number | null;
  amrHigh: number | null;
  slope: number | null;
  correlationR: number | null;
}

export interface LinearityDetail {
  id: string;
  studyRef: string;
  analyte: string;
  unit: string;
  method: string;
  allowableDeviationPct: number;
  state: string;
  slope: number | null;
  intercept: number | null;
  correlationR: number | null;
  isLinear: boolean | null;
  amrLow: number | null;
  amrHigh: number | null;
  signedOffBy: string | null;
  signedOffAtUtc: string | null;
  measurements: LinearityMeasurement[];
  levels: LinearityLevel[];
}

export interface CreateLinearityStudyRequest {
  analyte: string;
  unit: string;
  method: string;
  allowableDeviationPct: number;
}

// ── Detection Capability: LoB / LoD / LoQ (CLSI EP17) ───────────────────────

export const DETECTION_SAMPLE_KINDS = ['Blank', 'LowLevel'] as const;
export type DetectionSampleKind = (typeof DETECTION_SAMPLE_KINDS)[number];

export interface DetectionMeasurement {
  id: string;
  kind: string;
  assignedValue: number | null;
  measuredValue: number;
}

export interface LowLevelAssessment {
  assignedValue: number;
  replicateCount: number;
  mean: number;
  sd: number;
  cvPct: number;
  qualifiesForLoq: boolean;
}

export interface DetectionLimitListItem {
  id: string;
  studyRef: string;
  analyte: string;
  method: string;
  state: string;
  lob: number | null;
  lod: number | null;
  loq: number | null;
}

export interface DetectionLimitDetail {
  id: string;
  studyRef: string;
  analyte: string;
  unit: string;
  method: string;
  loqCvTargetPct: number;
  state: string;
  blankMean: number | null;
  blankSd: number | null;
  pooledLowSd: number | null;
  lob: number | null;
  lod: number | null;
  loq: number | null;
  signedOffBy: string | null;
  signedOffAtUtc: string | null;
  measurements: DetectionMeasurement[];
  lowLevels: LowLevelAssessment[];
}

export interface CreateDetectionLimitStudyRequest {
  analyte: string;
  unit: string;
  method: string;
  loqCvTargetPct: number;
}

// ── Reference-Interval Verification (CLSI EP28) ─────────────────────────────

export interface ReferenceSample {
  id: string;
  value: number;
  subjectRef: string | null;
  outside: boolean;
}

export interface ReferenceIntervalListItem {
  id: string;
  studyRef: string;
  analyte: string;
  population: string;
  claimedLower: number;
  claimedUpper: number;
  state: string;
  outsideCount: number | null;
  allowedOutside: number | null;
  verdict: string | null;
}

export interface ReferenceIntervalDetail {
  id: string;
  studyRef: string;
  analyte: string;
  unit: string;
  population: string;
  source: string;
  claimedLower: number;
  claimedUpper: number;
  state: string;
  sampleCount: number | null;
  outsideCount: number | null;
  allowedOutside: number | null;
  verdict: string | null;
  signedOffBy: string | null;
  signedOffAtUtc: string | null;
  samples: ReferenceSample[];
}

export interface CreateReferenceIntervalStudyRequest {
  analyte: string;
  unit: string;
  population: string;
  source: string;
  claimedLower: number;
  claimedUpper: number;
}

// ── Sigma Metrics ───────────────────────────────────────────────────────────

export interface SigmaAssessmentListItem {
  id: string;
  assessmentRef: string;
  analyte: string;
  allowableTotalErrorPct: number;
  biasPct: number;
  cvPct: number;
  sigmaValue: number;
  grade: string;
  state: string;
}

export interface SigmaAssessmentDetail {
  id: string;
  assessmentRef: string;
  analyte: string;
  unit: string;
  allowableTotalErrorPct: number;
  biasPct: number;
  cvPct: number;
  sigmaValue: number;
  grade: string;
  qcRecommendation: string;
  state: string;
  signedOffBy: string | null;
  signedOffAtUtc: string | null;
  /** The signed-off precision study whose within-lab CV is the CV input; null when typed. */
  sourcePrecisionStudyId: string | null;
  sourcePrecisionStudyRef: string | null;
}

export interface CreateSigmaAssessmentRequest {
  analyte: string;
  unit: string;
  allowableTotalErrorPct: number;
  biasPct: number;
  cvPct: number;
}

// ── Precision Study (CLSI EP05 / EP15) ──────────────────────────────────────

/** How the replicates were laid out — resolved by the backend at Calculate. */
export type PrecisionDesign =
  'RunsOnly' | 'DaysOnly' | 'DaysAndRuns' | 'SitesAndRuns' | 'SitesAndDays' | 'SitesDaysAndRuns';

export interface PrecisionMeasurement {
  id: string;
  runLabel: string;
  value: number;
  dayLabel: string | null;
  operator: string | null;
  instrument: string | null;
  reagentLot: string | null;
  calibratorLot: string | null;
  /** ISO date (yyyy-MM-dd). */
  measuredOn: string | null;
  /** The site (laboratory) of a multi-site study; null for a single site. */
  siteLabel: string | null;
}

/** A replicate as entered or imported; only run label and value are required. */
export interface AddPrecisionMeasurementRequest {
  runLabel: string;
  value: number;
  dayLabel?: string | null;
  operator?: string | null;
  instrument?: string | null;
  reagentLot?: string | null;
  calibratorLot?: string | null;
  measuredOn?: string | null;
  siteLabel?: string | null;
}

export interface PrecisionRun {
  siteLabel: string | null;
  dayLabel: string | null;
  runLabel: string;
  replicateCount: number;
  mean: number;
}

export interface PrecisionListItem {
  id: string;
  studyRef: string;
  analyte: string;
  level: string;
  state: string;
  repeatabilityCvPct: number | null;
  withinLabCvPct: number | null;
  meetsWithinLabClaim: boolean | null;
  seriesRef: string | null;
  design: PrecisionDesign | null;
}

/** Distinct levels of each intermediate-precision factor the replicates span. */
export interface PrecisionCoverage {
  days: number;
  runs: number;
  operators: number;
  instruments: number;
  reagentLots: number;
  calibratorLots: number;
  firstMeasuredOn: string | null;
  lastMeasuredOn: string | null;
  meetsEp15MinimumDesign: boolean;
  sites: number;
  /** EP05-A3 multi-site minimum: ≥ 3 sites, each ≥ 5 days or runs and ≥ 25 results. */
  meetsMultiSiteMinimumDesign: boolean;
}

export interface PrecisionSeriesMember {
  id: string;
  studyRef: string;
  level: string;
  state: string;
  withinLabCvPct: number | null;
}

/** A PT/EQA result for the analyte — between-laboratory context only. */
export interface PrecisionPtContext {
  id: string;
  ptRef: string;
  scheme: string;
  cycle: string;
  assignedValue: number;
  standardDeviation: number;
  schemeCvPct: number | null;
  zScore: number | null;
}

export interface PrecisionSeriesLevelRequest {
  level: string;
  claimedRepeatabilityCvPct: number | null;
  claimedWithinLabCvPct: number | null;
  claimedReproducibilityCvPct: number | null;
}

export interface CreatePrecisionSeriesRequest {
  analyte: string;
  unit: string;
  levels: PrecisionSeriesLevelRequest[];
}

export interface PrecisionSeriesCreated {
  seriesRef: string;
  studyIds: string[];
}

export interface PrecisionDetail {
  id: string;
  studyRef: string;
  analyte: string;
  unit: string;
  level: string;
  claimedRepeatabilityCvPct: number | null;
  claimedWithinLabCvPct: number | null;
  state: string;
  grandMean: number | null;
  repeatabilitySd: number | null;
  repeatabilityCvPct: number | null;
  betweenRunSd: number | null;
  betweenRunCvPct: number | null;
  withinLabSd: number | null;
  withinLabCvPct: number | null;
  meetsRepeatabilityClaim: boolean | null;
  meetsWithinLabClaim: boolean | null;
  signedOffBy: string | null;
  signedOffAtUtc: string | null;
  measurements: PrecisionMeasurement[];
  runs: PrecisionRun[];
  design: PrecisionDesign | null;
  betweenDaySd: number | null;
  betweenDayCvPct: number | null;
  repeatabilityDf: number | null;
  repeatabilityCvLowerPct: number | null;
  repeatabilityCvUpperPct: number | null;
  withinLabDf: number | null;
  withinLabCvLowerPct: number | null;
  withinLabCvUpperPct: number | null;
  repeatabilityVerificationLimitCvPct: number | null;
  withinLabVerificationLimitCvPct: number | null;
  seriesRef: string | null;
  seriesLevelCount: number;
  coverage: PrecisionCoverage;
  seriesMembers: PrecisionSeriesMember[];
  ptContext: PrecisionPtContext[];
  /** Manufacturer reproducibility claim (between-laboratory CV%). */
  claimedReproducibilityCvPct: number | null;
  /** Between-site component — multi-site studies only. */
  betweenSiteSd: number | null;
  betweenSiteCvPct: number | null;
  /** Reproducibility S_R = within-lab + between-site — multi-site studies only. */
  reproducibilitySd: number | null;
  reproducibilityCvPct: number | null;
  reproducibilityDf: number | null;
  reproducibilityCvLowerPct: number | null;
  reproducibilityCvUpperPct: number | null;
  reproducibilityVerificationLimitCvPct: number | null;
  /** Multi-site: reproducibility CV within the claim's UVL. */
  meetsReproducibilityClaim: boolean | null;
  /** Single site: within-lab CV within the reproducibility claim's UVL. */
  withinLabConsistentWithReproducibilityClaim: boolean | null;
}

export interface CreatePrecisionStudyRequest {
  analyte: string;
  unit: string;
  level: string;
  claimedRepeatabilityCvPct: number | null;
  claimedWithinLabCvPct: number | null;
  claimedReproducibilityCvPct: number | null;
}

// ── Outlier Detection & Normalisation (Tukey + modified-z) ──────────────────

export interface OutlierPoint {
  id: string;
  value: number;
  label: string | null;
  zScore: number;
  modifiedZScore: number;
  isOutlier: boolean;
}

export interface OutlierScreeningListItem {
  id: string;
  screeningRef: string;
  dataset: string;
  state: string;
  pointCount: number | null;
  outlierCount: number | null;
}

export interface OutlierScreeningDetail {
  id: string;
  screeningRef: string;
  dataset: string;
  unit: string;
  state: string;
  pointCount: number | null;
  mean: number | null;
  sd: number | null;
  median: number | null;
  q1: number | null;
  q3: number | null;
  tukeyLower: number | null;
  tukeyUpper: number | null;
  outlierCount: number | null;
  signedOffBy: string | null;
  signedOffAtUtc: string | null;
  points: OutlierPoint[];
}

export interface CreateOutlierScreeningRequest {
  dataset: string;
  unit: string;
}

// ── Carryover Study (CLSI EP10) ─────────────────────────────────────────────

export const CARRYOVER_KINDS = ['High', 'Low'] as const;
export type CarryoverKind = (typeof CARRYOVER_KINDS)[number];

export interface CarryoverReading {
  id: string;
  kind: string;
  sequence: number;
  value: number;
}

export interface CarryoverListItem {
  id: string;
  studyRef: string;
  analyte: string;
  state: string;
  carryoverPct: number | null;
  passes: boolean | null;
}

export interface CarryoverDetail {
  id: string;
  studyRef: string;
  analyte: string;
  unit: string;
  allowableCarryoverPct: number;
  state: string;
  meanHigh: number | null;
  firstLow: number | null;
  steadyLow: number | null;
  carryoverPct: number | null;
  passes: boolean | null;
  signedOffBy: string | null;
  signedOffAtUtc: string | null;
  readings: CarryoverReading[];
}

export interface CreateCarryoverStudyRequest {
  analyte: string;
  unit: string;
  allowableCarryoverPct: number;
}

// ── Lot-to-Lot Comparison ───────────────────────────────────────────────────

export interface LotPair {
  id: string;
  currentLotValue: number;
  newLotValue: number;
  sampleId: string | null;
}

export interface LotComparisonListItem {
  id: string;
  studyRef: string;
  analyte: string;
  currentLot: string;
  newLot: string;
  state: string;
  meanBiasPct: number | null;
  passes: boolean | null;
}

export interface LotComparisonDetail {
  id: string;
  studyRef: string;
  analyte: string;
  unit: string;
  currentLot: string;
  newLot: string;
  allowableBiasPct: number;
  state: string;
  pairCount: number | null;
  meanCurrent: number | null;
  meanNew: number | null;
  meanBiasPct: number | null;
  passes: boolean | null;
  signedOffBy: string | null;
  signedOffAtUtc: string | null;
  pairs: LotPair[];
}

export interface CreateLotComparisonRequest {
  analyte: string;
  unit: string;
  currentLot: string;
  newLot: string;
  allowableBiasPct: number;
}

// ── Interference / Specificity (CLSI EP07) ──────────────────────────────────

export const INTERFERENCE_KINDS = ['Control', 'Test'] as const;
export type InterferenceKind = (typeof INTERFERENCE_KINDS)[number];

export interface InterferenceMeasurement {
  id: string;
  isControl: boolean;
  interferent: string | null;
  value: number;
}

export interface InterferenceResult {
  interferent: string;
  replicateCount: number;
  meanTest: number;
  biasPct: number;
  significantInterference: boolean;
}

export interface InterferenceListItem {
  id: string;
  studyRef: string;
  analyte: string;
  state: string;
  interferentCount: number | null;
  significantCount: number | null;
}

export interface InterferenceDetail {
  id: string;
  studyRef: string;
  analyte: string;
  unit: string;
  allowableBiasPct: number;
  state: string;
  controlMean: number | null;
  interferentCount: number | null;
  significantCount: number | null;
  signedOffBy: string | null;
  signedOffAtUtc: string | null;
  measurements: InterferenceMeasurement[];
  results: InterferenceResult[];
}

export interface CreateInterferenceStudyRequest {
  analyte: string;
  unit: string;
  allowableBiasPct: number;
}

// ── Instrument-to-Instrument Comparability ──────────────────────────────────

export interface InstrumentReading {
  id: string;
  instrument: string;
  sampleId: string;
  value: number;
}

export interface InstrumentResult {
  instrument: string;
  pairedSamples: number;
  meanBiasPct: number;
  comparable: boolean;
}

export interface InstrumentComparabilityListItem {
  id: string;
  studyRef: string;
  analyte: string;
  referenceInstrument: string;
  state: string;
  instrumentCount: number | null;
  nonComparableCount: number | null;
}

export interface InstrumentComparabilityDetail {
  id: string;
  studyRef: string;
  analyte: string;
  unit: string;
  referenceInstrument: string;
  allowableBiasPct: number;
  state: string;
  instrumentCount: number | null;
  nonComparableCount: number | null;
  signedOffBy: string | null;
  signedOffAtUtc: string | null;
  readings: InstrumentReading[];
  results: InstrumentResult[];
}

export interface CreateInstrumentComparabilityRequest {
  analyte: string;
  unit: string;
  referenceInstrument: string;
  allowableBiasPct: number;
}

// ── Personnel Authorization Matrix (ISO 17025 §6.2.6) ───────────────────────

export const AUTHORIZATION_SCOPES = ['Perform', 'ReviewAndRelease', 'Train'] as const;
export type AuthorizationScope = (typeof AUTHORIZATION_SCOPES)[number];

export interface TestAuthorizationListItem {
  id: string;
  userId: string;
  testCatalogItemId: string;
  testCode: string;
  testName: string;
  scope: string;
  status: string;
  grantedOn: string;
  expiresOn: string;
}

export interface TestAuthorizationDetail {
  id: string;
  userId: string;
  testCatalogItemId: string;
  testCode: string;
  testName: string;
  competencyRecordId: string;
  competencySubject: string | null;
  scope: string;
  status: string;
  grantedBy: string;
  grantedOn: string;
  expiresOn: string;
  suspensionReason: string | null;
  revocationReason: string | null;
}

export interface GrantTestAuthorizationRequest {
  userId: string;
  testCatalogItemId: string;
  competencyRecordId: string;
  scope: AuthorizationScope;
  password: string;
  pin: string;
}

// ── Metrological Traceability (ISO 17025 §6.5) ──────────────────────────────

export const REFERENCE_STANDARD_TYPES = ['CertifiedReferenceMaterial', 'ReferenceStandard', 'WorkingStandard'] as const;
export type ReferenceStandardType = (typeof REFERENCE_STANDARD_TYPES)[number];

export interface ReferenceStandardListItem {
  id: string;
  standardRef: string;
  name: string;
  type: string;
  traceableTo: string;
  status: string;
  expiresOn: string | null;
  branchId: string | null;
  departmentId: string | null;
}

export interface ReferenceStandardDetail {
  id: string;
  standardRef: string;
  name: string;
  type: string;
  traceableTo: string;
  manufacturer: string | null;
  lotNumber: string | null;
  certificateNumber: string | null;
  certifiedValue: string | null;
  uncertaintyStatement: string | null;
  receivedOn: string;
  expiresOn: string | null;
  status: string;
  quarantineReason: string | null;
  branchId: string | null;
  departmentId: string | null;
}

export interface RegisterReferenceStandardRequest {
  name: string;
  type: ReferenceStandardType;
  traceableTo: string;
  manufacturer: string | null;
  lotNumber: string | null;
  certificateNumber: string | null;
  certifiedValue: string | null;
  uncertaintyStatement: string | null;
  receivedOn: string;
  expiresOn: string | null;
  branchId: string | null;
  departmentId: string | null;
}

export interface RegisterEquipmentRequest {
  name: string;
  serialNumber: string;
  location: string | null;
  calibrationIntervalDays: number;
  gracePeriodDays: number;
  branchId: string | null;
  departmentId: string | null;
}
export interface LogCalibrationRequest { performedAt: string; provider: string; result: string; certificateFileId: string | null; }
export interface LogMaintenanceRequest { performedAt: string; workDescription: string; certificateFileId: string | null; }

// ── Competency & Training ────────────────────────────────────────────────────

export interface AssessmentResult { id: string; score: number; assessorId: string; assessedAtUtc: string; }

export interface CompetencyListItem {
  id: string;
  traineeId: string;
  subject: string;
  status: string;
  expiresAt: string | null;
}

export interface CompetencyDetail {
  id: string;
  traineeId: string;
  subject: string;
  documentId: string | null;
  status: string;
  validityMonths: number;
  expiresAt: string | null;
  authorizedBy: string | null;
  revocationReason: string | null;
  assessments: AssessmentResult[];
}

export interface AssignCompetencyRequest { traineeId: string; subject: string; documentId: string | null; validityMonths: number; }
export interface ScoreAssessmentRequest { score: number; }
export interface RevokeCompetencyRequest { reason: string; }

export interface TrainingAssignment {
  id: string;
  traineeId: string;
  subject: string;
  documentId: string | null;
  dueDate: string;
  completed: boolean;
  completedAtUtc: string | null;
}

export interface AssignTrainingRequest { traineeId: string; subject: string; documentId: string | null; dueDate: string; }

// ── Risk & Governance ────────────────────────────────────────────────────────

/** Common risk categories (backend accepts any string; these avoid magic-string drift). */
export const RISK_CATEGORIES = ['Operational', 'Technical', 'Compliance', 'Safety', 'Financial', 'Strategic'] as const;
export type RiskCategory = (typeof RISK_CATEGORIES)[number];

/** Residual RPN above this threshold is flagged high-risk (mirrors RiskItem.HighResidualThreshold). */
export const HIGH_RESIDUAL_RPN_THRESHOLD = 12;

export interface MitigationAction {
  id: string;
  description: string;
  ownerId: string;
  dueDate: string;
  completed: boolean;
}

export interface RiskListItem {
  id: string;
  riskRef: string;
  title: string;
  category: string;
  status: string;
  rpn: number;
  residualRpn: number | null;
  branchId: string | null;
  departmentId: string | null;
}

export interface RiskDetail {
  id: string;
  riskRef: string;
  title: string;
  category: string;
  status: string;
  likelihood: number;
  impact: number;
  rpn: number;
  residualLikelihood: number | null;
  residualImpact: number | null;
  residualRpn: number | null;
  actions: MitigationAction[];
}

export interface AssessRiskRequest { title: string; category: string; likelihood: number; impact: number; branchId: string | null; departmentId: string | null; }
export interface AddMitigationRequest { description: string; ownerId: string; dueDate: string; }
export interface ResidualAssessmentRequest { likelihood: number; impact: number; }

// ── Change Control ───────────────────────────────────────────────────────────

export const CHANGE_IMPACT_LEVELS = ['Low', 'Medium', 'High'] as const;
export type ChangeImpactLevel = (typeof CHANGE_IMPACT_LEVELS)[number];

export interface ChangeListItem {
  id: string;
  changeRef: string;
  title: string;
  status: string;
  riskItemId: string | null;
  impactLevel: string;
  isEmergency: boolean;
  branchId: string | null;
  departmentId: string | null;
}

export interface ChangeDetail {
  id: string;
  changeRef: string;
  title: string;
  impactAnalysis: string;
  status: string;
  proposedBy: string;
  riskItemId: string | null;
  approvedBy: string | null;
  approvedAtUtc: string | null;
  rejectionReason: string | null;
  implementationNotes: string | null;
  changeEffective: boolean | null;
  postImplementationReviewNotes: string | null;
  postImplementationReviewedBy: string | null;
  postImplementationReviewedAtUtc: string | null;
  impactLevel: string;
  isEmergency: boolean;
  retrospectiveDeadline: string | null;
  ratifiedBy: string | null;
  ratifiedAtUtc: string | null;
}

export interface ProposeChangeRequest { title: string; impactAnalysis: string; impactLevel: ChangeImpactLevel; branchId: string | null; departmentId: string | null; }
export interface ProposeEmergencyChangeRequest { title: string; impactAnalysis: string; retrospectiveDeadline: string; branchId: string | null; departmentId: string | null; }
export interface RatifyChangeRequest { implementationNotes: string; password: string; pin: string; }
export interface ReviewChangeRequest { effective: boolean; notes: string; }
export interface LinkRiskRequest { riskItemId: string; }
export interface RejectChangeRequest { reason: string; }
export interface CloseChangeRequest { implementationNotes: string; }

// ── Management Review ────────────────────────────────────────────────────────

export interface ReviewDecision {
  id: string;
  description: string;
  ownerId: string;
  dueDate: string;
}

export interface ReviewListItem {
  id: string;
  reviewRef: string;
  title: string;
  reviewDate: string;
  status: string;
  decisionCount: number;
  branchId: string | null;
  departmentId: string | null;
}

export interface ReviewDetail {
  id: string;
  reviewRef: string;
  title: string;
  reviewDate: string;
  participants: string;
  status: string;
  minutes: string | null;
  closedBy: string | null;
  decisions: ReviewDecision[];
  agenda: string | null;
  meetingLink: string | null;
}

/** Participants are user ids; names are resolved server-side. Empty meetingLink → one is generated. */
export interface ScheduleReviewRequest {
  title: string;
  reviewDate: string;
  participantUserIds: string[];
  agenda: string | null;
  meetingLink: string | null;
  branchId: string | null;
  departmentId: string | null;
}
export interface AddDecisionRequest { description: string; ownerId: string; dueDate: string; }
export interface CloseReviewRequest { minutes: string; password: string; pin: string; }

// ── Supplier Quality ─────────────────────────────────────────────────────────

/** Common supplier classifications (backend accepts any string; kept for consistency). */
export const SUPPLIER_TYPES = ['Reagents', 'Consumables', 'Equipment', 'Calibration', 'ReferenceMaterials', 'Services'] as const;
export type SupplierType = (typeof SUPPLIER_TYPES)[number];

export interface SupplierCertificate {
  id: string;
  certificateType: string;
  expiresAt: string;
  fileId: string | null;
}

export interface SupplierListItem {
  id: string;
  supplierRef: string;
  name: string;
  supplierType: string;
  status: string;
  isOutsourcedClinicalService: boolean;
  branchId: string | null;
  departmentId: string | null;
}

// ── Supplier contract / SLA register & corrective-action requests (HQMS M16) ───

export const CONTRACT_STATUSES = ['Active', 'Terminated'] as const;
export const SUPPLIER_CAR_STATUSES = ['Open', 'ResponseReceived', 'Closed'] as const;

export interface SupplierContract {
  id: string; contractRef: string; title: string; startDate: string; endDate: string;
  slaSummary: string | null; status: string; terminationReason: string | null; isExpired: boolean;
}
export interface SupplierCar {
  id: string; description: string; raisedOn: string; dueDate: string | null; status: string;
  responseNote: string | null; responseOn: string | null; effective: boolean | null;
  closureNote: string | null; isOverdue: boolean;
}
export interface OutsourcedService {
  id: string; supplierRef: string; name: string; serviceScope: string | null; status: string;
  activeContracts: number; openCars: number; latestEvaluationScore: number | null;
}

export interface SupplierDetail {
  id: string;
  supplierRef: string;
  name: string;
  supplierType: string;
  status: string;
  registeredBy: string;
  approvedBy: string | null;
  suspensionReason: string | null;
  certificates: SupplierCertificate[];
  isOutsourcedClinicalService: boolean;
  serviceScope: string | null;
  contracts: SupplierContract[];
  cars: SupplierCar[];
}

export interface AddContractRequest { title: string; startDate: string; endDate: string; slaSummary: string | null; }
export interface TerminateContractRequest { reason: string; }
export interface RaiseSupplierCarRequest { description: string; raisedOn: string; dueDate: string | null; }
export interface RecordCarResponseRequest { note: string; on: string; }
export interface CloseSupplierCarRequest { effective: boolean; closureNote: string; }

export interface SupplierEvaluation {
  id: string;
  supplierId: string;
  periodStart: string;
  periodEnd: string;
  weightedTotal: number;
  evaluatedBy: string;
  criteria: string;
}

export interface RegisterSupplierRequest { name: string; supplierType: string; isOutsourcedClinicalService: boolean; serviceScope: string | null; branchId: string | null; departmentId: string | null; }
export interface AddCertificateRequest { certificateType: string; expiresAt: string; fileId: string | null; }
export interface SuspendSupplierRequest { reason: string; }
export interface EvaluationCriterion { criterion: string; weight: number; score: number; }
export interface RecordEvaluationRequest { periodStart: string; periodEnd: string; criteria: EvaluationCriterion[]; }

// ── Analytical Quality: QC / Westgard ────────────────────────────────────────

export interface QcProfile {
  id: string;
  analyte: string;
  instrument: string;
  controlLot: string;
  targetMean: number;
  targetSd: number;
  isActive: boolean;
}

export interface QcRun {
  id: string;
  profileId: string;
  value: number;
  zScore: number;
  outcome: string;
  violatedRules: string;
  operator: string;
  measuredAtUtc: string;
  troubleshootingNote: string | null;
}

export interface CreateQcProfileRequest { analyte: string; instrument: string; controlLot: string; targetMean: number; targetSd: number; }
export interface RecordQcRunRequest { value: number; operator: string; }
export interface QcTroubleshootRequest { note: string; }

// ── Analytical Quality: Method Validation ────────────────────────────────────

export interface StudyReplicate { id: string; level: string; measured: number; reference: number | null; }

export interface ValidationStudyListItem {
  id: string;
  studyRef: string;
  analyte: string;
  protocol: string;
  state: string;
  passed: boolean | null;
}

export interface ValidationStudyDetail {
  id: string;
  studyRef: string;
  analyte: string;
  protocol: string;
  totalAllowableError: number;
  state: string;
  meanBias: number | null;
  cv: number | null;
  passed: boolean | null;
  signedOffBy: string | null;
  signedOffAtUtc: string | null;
  replicates: StudyReplicate[];
  /** Per-level precision, bias and total-error verdict (V-D1: never pooled across levels). */
  levels: ValidationLevelResult[];
}

export interface ValidationLevelResult {
  level: string;
  replicates: number;
  mean: number;
  sd: number;
  cv: number;
  bias: number | null;
  totalError: number;
  passes: boolean;
}

export interface ConfigureStudyRequest { analyte: string; protocol: string; totalAllowableError: number; }
export interface EnterReplicateRequest { level: string; measured: number; reference: number | null; }

// ── Analytical Quality: Proficiency Testing ──────────────────────────────────

export interface PtEnrollment {
  id: string;
  ptRef: string;
  scheme: string;
  analyte: string;
  cycle: string;
  submittedValue: number | null;
  assignedValue: number | null;
  zScore: number | null;
  performance: string;
}

export interface EnrollPtRequest { scheme: string; analyte: string; cycle: string; }
export interface RecordPtResultRequest { submitted: number; assigned: number; standardDeviation: number; }

// ── Records & Retention ──────────────────────────────────────────────────────

export const RETENTION_CLASSES = ['FiveYears', 'TenYears', 'Permanent'] as const;
export type RetentionClass = (typeof RETENTION_CLASSES)[number];

/** Modules whose records are archived (informative options for the archive form). */
export const ARCHIVE_SOURCE_MODULES = [
  'Nonconformance', 'Audit', 'Document', 'Equipment', 'Competency',
  'Risk', 'Change', 'ManagementReview', 'Supplier', 'ValidationStudy',
] as const;

export interface ArchiveListItem {
  id: string;
  archiveRef: string;
  sourceModule: string;
  sourceRef: string;
  retentionClass: string;
  archivedOn: string;
  retentionExpiry: string | null;
  state: string;
  isOnLegalHold: boolean;
}

export interface ArchiveRecordRequest {
  sourceModule: string;
  sourceRef: string;
  snapshotFileId: string;
  retentionClass: RetentionClass;
}

// ── Organization & Reference Data ────────────────────────────────────────────

export interface Branch {
  id: string;
  code: string;
  name: string;
  city: string | null;
  isActive: boolean;
}

export interface Department {
  id: string;
  branchId: string;
  code: string;
  name: string;
  isActive: boolean;
}

export interface TestCatalogItem {
  id: string;
  testCode: string;
  testName: string;
  methodology: string;
  turnaroundHours: number;
  isActive: boolean;
}

export interface LovEntry {
  id: string;
  category: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  nameFr: string | null;
  sortOrder: number;
  isActive: boolean;
}

export interface CreateBranchRequest { code: string; name: string; city: string | null; }
export interface CreateDepartmentRequest { branchId: string; code: string; name: string; }
export interface CreateTestRequest { testCode: string; testName: string; methodology: string; turnaroundHours: number; }
export interface UpsertLovRequest {
  category: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  nameFr: string | null;
  sortOrder: number;
}

// ── Notifications administration ─────────────────────────────────────────────

/** Event keys the backend dispatcher raises (NotificationPolicies constants). */
export const NOTIFICATION_EVENT_KEYS = [
  'NC_RAISED', 'DOC_PUBLISHED', 'EQUIP_CALIB_DUE', 'EQUIP_LOCKED_OUT',
  'COMP_EXPIRED', 'RISK_HIGH_RESIDUAL', 'SUP_SUSPENDED', 'SLA_ESCALATED',
] as const;
export type NotificationEventKey = (typeof NOTIFICATION_EVENT_KEYS)[number];

export interface NotificationRule {
  id: string;
  eventKey: string;
  recipientRoles: string;
  emailEnabled: boolean;
  subjectTemplate: string;
  bodyTemplate: string;
  isActive: boolean;
}

export interface UpsertNotificationRuleRequest {
  eventKey: string;
  recipientRoles: string;
  emailEnabled: boolean;
  subjectTemplate: string;
  bodyTemplate: string;
}

export interface DispatchMonitorItem {
  id: string;
  eventKey: string;
  recipientUserId: string;
  recipientEmail: string | null;
  subject: string;
  emailStatus: string;
  error: string | null;
  createdAtUtc: string;
}

/** Per-tenant mail sender identity + branding (transport credentials stay server-side). */
export interface MailSettings {
  fromName: string;
  fromAddress: string;
  replyTo: string | null;
  enabled: boolean;
  brandColor: string | null;
  footerNote: string | null;
  configured: boolean;
}

export interface UpdateMailSettingsRequest {
  fromName: string;
  fromAddress: string;
  replyTo: string | null;
  enabled: boolean;
  brandColor: string | null;
  footerNote: string | null;
}

// ── Tasks & SLA ──────────────────────────────────────────────────────────────

export interface WorkTask {
  id: string;
  subject: string;
  subjectRef: string | null;
  assigneeUserId: string | null;
  assigneeRole: string | null;
  dueDate: string;
  status: string;
  overdue: boolean;
}

/** One item in the unified "My Tasks" action centre (see MyActionDto on the server). */
export interface MyAction {
  taskId: string | null;
  category: string;
  reference: string;
  title: string;
  actionType: string;
  dueDate: string | null;
  overdue: boolean;
  priority: string;
  status: string;
  link: string | null;
}

/** A task must name a user or a role (TASK-002). */
export interface CreateTaskRequest {
  subject: string;
  subjectRef: string | null;
  assigneeUserId: string | null;
  assigneeRole: string | null;
  dueDate: string;
}

export interface SlaDefinition {
  id: string;
  module: string;
  severity: string;
  targetHours: number;
}

export interface UpsertSlaRequest { module: string; severity: string; targetHours: number; }

// ── Measurement Uncertainty (ISO 17025 §7.6) ─────────────────────────────────

export const UNCERTAINTY_COMPONENT_TYPES = ['TypeA', 'TypeB'] as const;
export type UncertaintyComponentType = (typeof UNCERTAINTY_COMPONENT_TYPES)[number];

export interface UncertaintyComponent {
  id: string;
  name: string;
  type: string;
  relativeStandardUncertainty: number;
  source: string | null;
  /** Set when the figure was imported from a signed-off precision study. */
  sourcePrecisionStudyId: string | null;
}

export interface UncertaintyBudgetListItem {
  id: string;
  budgetRef: string;
  analyte: string;
  method: string;
  level: string;
  status: string;
  expandedUncertainty: number | null;
  meetsTarget: boolean | null;
}

export interface UncertaintyBudgetDetail {
  id: string;
  budgetRef: string;
  analyte: string;
  method: string;
  unit: string;
  level: string;
  coverageFactor: number;
  targetExpandedUncertainty: number | null;
  status: string;
  combinedStandardUncertainty: number | null;
  expandedUncertainty: number | null;
  meetsTarget: boolean | null;
  approvedBy: string | null;
  approvedAtUtc: string | null;
  components: UncertaintyComponent[];
}

export interface CreateUncertaintyBudgetRequest {
  analyte: string;
  method: string;
  unit: string;
  level: string;
  coverageFactor: number;
  targetExpandedUncertainty: number | null;
}

export interface AddUncertaintyComponentRequest {
  name: string;
  type: UncertaintyComponentType;
  relativeStandardUncertainty: number;
  source: string | null;
}

// ── Compliance Ledger ────────────────────────────────────────────────────────

/** One hash-chained, append-only audit-trail entry. */
export interface AuditTrailEntry {
  id: string;
  tenantId: string;
  sequence: number;
  eventId: string;
  eventType: string;
  payload: string;
  occurredAtUtc: string;
  prevHash: string;
  entryHash: string;
}

/** One field-level change row (Part 11 §11.10(e)): who changed what, from → to. */
export interface FieldChange {
  id: string;
  tenantId: string | null;
  entityType: string;
  entityId: string;
  action: string;
  property: string | null;
  oldValue: string | null;
  newValue: string | null;
  actorId: string | null;
  actor: string;
  occurredAtUtc: string;
}

/** A 21 CFR Part 11 electronic-signature record (§11.50/§11.70). */
export interface SignatureRecord {
  id: string;
  tenantId: string;
  signerId: string;
  signerDisplay: string;
  meaning: string;
  subjectRef: string;
  contentHash: string;
  signedAtUtc: string;
}

/** A security-relevant event (logins, lockouts, MFA challenges…). */
export interface SecurityEvent {
  id: string;
  tenantId: string | null;
  eventType: string;
  actor: string | null;
  ipAddress: string | null;
  detail: string | null;
  occurredAtUtc: string;
}

/** Result of on-demand hash-chain verification over the tenant's audit trail. */
export interface ChainVerification {
  ok: boolean;
  verifiedEntries: number;
  brokenAtSequence: number | null;
}

/** Pre-authentication branding for a laboratory's own sign-in address. */
export interface Workspace {
  name: string;
}

// ── Mortality, Morbidity & Peer Review (HQMS M10) ─────────────────────────────

export const DEATH_CLASSIFICATIONS = ['Expected', 'Unexpected', 'PotentiallyPreventable', 'Preventable'] as const;
export type DeathClassification = (typeof DEATH_CLASSIFICATIONS)[number];
export const MORTALITY_STATUSES = ['Reported', 'Classified', 'SecondReviewed', 'CommitteeDiscussed', 'Closed'] as const;
export const COMPLICATION_TYPES = ['ReturnToTheatre', 'UnplannedIcuAdmission', 'UnplannedReadmission', 'HospitalAcquiredCondition', 'Other'] as const;
export type ComplicationType = (typeof COMPLICATION_TYPES)[number];
export const COMPLICATION_SEVERITIES = ['Minor', 'Moderate', 'Severe', 'LifeThreatening'] as const;
export type ComplicationSeverity = (typeof COMPLICATION_SEVERITIES)[number];
export const COMPLICATION_STATUSES = ['Reported', 'Reviewed', 'Closed'] as const;

export interface MortalityListItem {
  id: string; reviewRef: string; patientRef: string; unit: string; deathDateUtc: string;
  classification: string | null; requiresSecondReview: boolean; status: string;
}
export interface MortalityDetail {
  id: string; reviewRef: string; patientRef: string; unit: string; departmentId: string | null; deathDateUtc: string;
  primaryDiagnosis: string | null; status: string; classification: string | null; requiresSecondReview: boolean;
  firstReviewerId: string | null; classificationFindings: string | null;
  secondReviewerId: string | null; secondReviewNotes: string | null; secondReviewerConcurs: boolean | null;
  committeeLearnings: string | null;
}
export interface ComplicationListItem {
  id: string; caseRef: string; patientRef: string; unit: string; type: string; severity: string;
  occurredDateUtc: string; preventable: boolean | null; status: string;
}
export interface ComplicationDetail {
  id: string; caseRef: string; patientRef: string; unit: string; departmentId: string | null; type: string;
  severity: string; occurredDateUtc: string; description: string; status: string;
  reviewedBy: string | null; reviewNotes: string | null; preventable: boolean | null; reviewedAtUtc: string | null;
}
export interface MortalityRates {
  fromUtc: string; toUtc: string; patientDays: number;
  deaths: number; mortalityRatePer1000: number | null;
  expected: number; unexpected: number; potentiallyPreventable: number; preventable: number;
  complications: number; preventableComplications: number;
}

export interface ReportMortalityRequest {
  patientRef: string; unit: string; deathDateUtc: string; primaryDiagnosis: string | null; departmentId: string | null;
}
export interface ClassifyMortalityRequest { classification: DeathClassification; findings: string; }
export interface SecondReviewRequest { notes: string; concurs: boolean; }
export interface CommitteeDiscussedRequest { learnings: string; }
export interface ReportComplicationRequest {
  patientRef: string; unit: string; type: ComplicationType; severity: ComplicationSeverity;
  occurredDateUtc: string; description: string; departmentId: string | null;
}
export interface ReviewComplicationRequest { notes: string; preventable: boolean; }

// ── Credentialing & Privileging (HQMS M13) ────────────────────────────────────

export const PRACTITIONER_STATUSES = ['Pending', 'Credentialed', 'Suspended'] as const;
export const CREDENTIAL_TYPES = ['MedicalLicence', 'NursingLicence', 'BoardCertification', 'Bls', 'Acls', 'Other'] as const;
export type CredentialType = (typeof CREDENTIAL_TYPES)[number];
export const PRIVILEGE_STATUSES = ['Requested', 'Granted', 'Denied', 'Expired'] as const;

export interface PractitionerListItem {
  id: string; practitionerRef: string; fullName: string; specialty: string; status: string;
  appointedUntil: string | null; grantedPrivileges: number; verifiedLicences: number;
}
export interface Licence {
  id: string; type: string; identifier: string; issuer: string; expiresOn: string; expired: boolean;
  verificationStatus: string; verifiedBy: string | null; verificationSource: string | null; verifiedAtUtc: string | null;
}
export interface Privilege {
  id: string; name: string; status: string; grantedUntil: string | null; denialReason: string | null;
}
export interface PractitionerDetail {
  id: string; practitionerRef: string; fullName: string; specialty: string; status: string;
  appointedUntil: string | null; suspensionReason: string | null; licences: Licence[]; privileges: Privilege[];
}
export interface ExpiringCredential {
  practitionerId: string; practitionerRef: string; fullName: string; licenceId: string; type: string;
  identifier: string; expiresOn: string; daysToExpiry: number; tier: string;
}
export interface PrivilegeCheckResult {
  practitionerId: string; practitionerRef: string; fullName: string; privilegeName: string;
  holds: boolean; practitionerStatus: string; detail: string | null;
}

export interface RegisterPractitionerRequest { fullName: string; specialty: string; }
export interface AddLicenceRequest { type: CredentialType; identifier: string; issuer: string; expiresOn: string; }
export interface VerifyLicenceRequest { source: string; }
export interface RequestPrivilegeRequest { name: string; }
export interface GrantPrivilegeRequest { grantedUntil: string | null; }
export interface DenyPrivilegeRequest { reason: string; }
export interface CredentialRequest { appointedUntil: string; }
export interface SuspendPractitionerRequest { reason: string; }

// ── Environment of Care & Emergency Preparedness (HQMS M15) ───────────────────

export const ROUND_TYPES = ['FireSafety', 'InfectionControl', 'GeneralSafety', 'HazardousMaterials', 'Utilities', 'Security'] as const;
export type RoundType = (typeof ROUND_TYPES)[number];
export const ROUND_STATUSES = ['Scheduled', 'InProgress', 'Completed'] as const;
export const FINDING_SEVERITIES = ['Low', 'Medium', 'High', 'Critical'] as const;
export type FindingSeverity = (typeof FINDING_SEVERITIES)[number];
export const DRILL_TYPES = ['Fire', 'Evacuation', 'CodeBlue', 'Disaster', 'Hazmat', 'ActiveShooter'] as const;
export type DrillType = (typeof DRILL_TYPES)[number];
export const DRILL_STATUSES = ['Scheduled', 'Executed', 'Evaluated'] as const;

export interface RoundListItem {
  id: string; roundRef: string; area: string; type: string; scheduledDate: string; status: string;
  openFindings: number; totalFindings: number;
}
export interface RoundFinding {
  id: string; description: string; severity: string; status: string; correctiveNote: string | null; resolvedAtUtc: string | null;
  raisedNcRef: string | null;
}
export interface RoundDetail {
  id: string; roundRef: string; area: string; type: string; scheduledDate: string; status: string;
  conductedBy: string | null; completedAtUtc: string | null; findings: RoundFinding[];
}
export interface DrillListItem {
  id: string; drillRef: string; type: string; location: string; scheduledDate: string; status: string;
  participantCount: number | null; evaluationScore: number | null; effectiveness: string | null;
}
export interface DrillDetail {
  id: string; drillRef: string; type: string; location: string; scheduledDate: string; status: string;
  executedAtUtc: string | null; participantCount: number | null; evaluationScore: number | null;
  effectiveness: string | null; improvementNotes: string | null;
}
export interface EocSummary {
  roundsScheduled: number; roundsCompleted: number; openFindings: number; criticalOpenFindings: number;
  drillsScheduled: number; drillsEvaluated: number; meanDrillScore: number | null;
}

export interface ScheduleRoundRequest { area: string; type: RoundType; scheduledDate: string; }
export interface AddFindingRequest { description: string; severity: FindingSeverity; }
export interface ResolveFindingRequest { note: string; }
export interface ScheduleDrillRequest { type: DrillType; location: string; scheduledDate: string; }
export interface ExecuteDrillRequest { executedAtUtc: string; participantCount: number; }
export interface EvaluateDrillRequest { score: number; improvementNotes: string; }

// ── Register engine ──────────────────────────────────────────────────────────
/** Display text in the three shipped languages. */
export interface RegisterText { en: string; ar: string; fr: string; }
export type RegisterFieldType = 'Text' | 'LongText' | 'Number' | 'Date' | 'Choice' | 'YesNo';
export interface RegisterChoice { value: string; label: RegisterText; }
export interface RegisterField { key: string; label: RegisterText; type: RegisterFieldType; required: boolean; choices: RegisterChoice[]; }
export interface RegisterStage { key: string; label: RegisterText; }
/** One version of a register: what a record of it holds and the stages it passes through. */
export interface RegisterDefinition {
  id: string; code: string; version: number; name: RegisterText; refPrefix: string; frameworks: string[];
  fields: RegisterField[]; stages: RegisterStage[]; confidential: boolean;
  /** Set when every record of the register is raised against a record of that kind. */
  source: RegisterSourceKind | null;
}
/** The kind of record in another module that a register's records are raised against. */
export type RegisterSourceKind = 'Equipment' | 'QcRun' | 'PtPlan' | 'ReferenceStandard';
/** A record a new register record can be raised against. */
export interface RegisterSourceOption { id: string; label: string; }
/** A register record as listed on the page of the record it was raised against. */
export interface LinkedRegisterRecord {
  id: string; registerCode: string; registerName: RegisterText; recordRef: string; title: string;
  stageLabel: RegisterText | null; status: RegisterRecordStatus; sourceId: string; sourceRef: string; createdAtUtc: string;
}
export interface RegisterSummary {
  code: string; name: RegisterText; refPrefix: string; frameworks: string[]; openRecords: number; totalRecords: number;
  confidential: boolean;
}
export type RegisterRecordStatus = 'Open' | 'Closed' | 'Voided';
export const REGISTER_RECORD_STATUSES: readonly RegisterRecordStatus[] = ['Open', 'Closed', 'Voided'];
export interface SaveRegisterRecordRequest {
  title: string; values: Record<string, string | null>; ownerUserId: string | null; dueDate: string | null;
  /** Read when the record is created, in a register that has a source. */
  sourceId?: string | null;
}
export interface RegisterRecordListItem {
  id: string; recordRef: string; title: string; stageKey: string; stageLabel: RegisterText | null;
  status: RegisterRecordStatus; ownerUserId: string | null; dueDate: string | null; createdAtUtc: string;
}
export interface RegisterStageChange { fromStage: string; toStage: string; byUserId: string; atUtc: string; comment: string | null; }
/** A stored file attached to a record as evidence. */
export interface RegisterEvidence { id: string; fileId: string; fileName: string; addedByUserId: string; addedAtUtc: string; }
/** A record with the definition version it was captured under. */
export interface RegisterRecordDetail {
  id: string; recordRef: string; title: string; values: Record<string, string>; stageKey: string;
  status: RegisterRecordStatus; ownerUserId: string | null; dueDate: string | null; voidReason: string | null;
  createdAtUtc: string; createdBy: string | null; definition: RegisterDefinition; history: RegisterStageChange[];
  evidence: RegisterEvidence[]; linkedNcId: string | null; linkedNcRef: string | null;
  sourceKind: RegisterSourceKind | null; sourceId: string | null; sourceRef: string | null;
}

// ── Observation audits ──────────────────────────────────────────────────────
export type ObservationAuditStatus = 'Recorded' | 'Voided';
export const OBSERVATION_AUDIT_STATUSES: readonly ObservationAuditStatus[] = ['Recorded', 'Voided'];

/** A shipped observation tool; names come from i18n (obs.tool.{code}, obs.crit.{code}.{criterion}). */
export interface ObservationTool { code: string; criteria: string[]; }
export interface ObservationCount { criterionKey: string; opportunities: number; compliant: number; }
export interface RecordObservationAuditRequest {
  toolCode: string; unit: string; observedOn: string; counts: ObservationCount[];
  notes: string | null; departmentId: string | null;
}
export interface ObservationAuditListItem {
  id: string; auditRef: string; toolCode: string; unit: string; observedOn: string;
  opportunities: number; compliant: number; compliancePercent: number | null; status: ObservationAuditStatus;
}
export interface ObservationAuditDetail extends ObservationAuditListItem {
  departmentId: string | null; observerUserId: string; observerName: string | null; notes: string | null;
  voidReason: string | null; voidedAtUtc: string | null; counts: ObservationCount[];
}
export interface ObservationUnitMonth {
  unit: string; month: string; audits: number; opportunities: number; compliant: number; compliancePercent: number | null;
}
export interface ObservationCriterionTotal {
  criterionKey: string; opportunities: number; compliant: number; compliancePercent: number | null;
}
/** Compliance of one tool over whole months; a percentage is null where nothing was observed. */
export interface ObservationCompliance {
  toolCode: string; from: string; to: string; audits: number; opportunities: number; compliant: number;
  compliancePercent: number | null; byUnitAndMonth: ObservationUnitMonth[]; byCriterion: ObservationCriterionTotal[];
}
/** Records an indicator period from a tool's audits; unit null means every unit. */
export interface RecordMeasurementFromObservationsRequest { toolCode: string; period: string; unit: string | null; }
