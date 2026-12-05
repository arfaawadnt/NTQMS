namespace NT.QAMS.Domain.Registers;

/// <summary>A register the platform ships: its code and the current description of it.</summary>
public sealed record SystemRegister(string Code, RegisterSpec Spec);

/// <summary>
/// The registers every client gets. Each is a small quality record — a few
/// fields, an owner, a due date and a short stage pipeline — that does not
/// justify a module of its own. Changing an entry here ships a new version of
/// that register at the next start-up; existing records keep their version.
/// <para>
/// None of these registers holds stock quantities: NT.QMS is not an inventory
/// system. Reagent lot acceptance records the quality decision on a lot, not how
/// much of it is on the shelf.
/// </para>
/// <para>
/// Four registers record what follows a failure in another module — an
/// out-of-tolerance instrument, a QC rule violation, an examination with no PT
/// scheme, a measurand's traceability. They name the instrument, run or
/// examination by reference text; they do not link to its record.
/// </para>
/// <para>
/// Three registers are confidential (appraisals, staffing, budget): see
/// <see cref="RegisterSpec.Confidential"/>.
/// </para>
/// </summary>
public static class SystemRegisterCatalog
{
    public const string FrameworkGahar = "gahar";
    public const string FrameworkWho = "who";
    public const string FrameworkIso = "iso";

    public const string ExternalDocuments = "external-documents";
    public const string HazardousMaterials = "hazardous-materials";
    public const string WasteManagement = "waste-management";
    public const string BiosafetyRiskAssessments = "biosafety-risk-assessments";
    public const string ContinuityPlans = "continuity-plans";
    public const string PurchaseQualityReviews = "purchase-quality-reviews";
    public const string ReagentLotAcceptance = "reagent-lot-acceptance";
    public const string ReferralLaboratories = "referral-laboratories";
    public const string ServiceAgreements = "service-agreements";
    public const string Opportunities = "opportunities";
    public const string LisValidations = "lis-validations";
    public const string InterfaceVerifications = "interface-verifications";
    public const string OotImpactAssessments = "oot-impact-assessments";
    public const string QcExceptions = "qc-exceptions";
    public const string AlternativeAssessments = "alternative-assessments";
    public const string TraceabilityChains = "traceability-chains";
    public const string PerformanceAppraisals = "performance-appraisals";
    public const string StaffingPlans = "staffing-plans";
    public const string BudgetReviews = "budget-reviews";

    private static readonly string[] AllFrameworks = [];
    private static readonly string[] WhoAndIso = [FrameworkWho, FrameworkIso];
    private static readonly string[] IsoAndGahar = [FrameworkIso, FrameworkGahar];
    private static readonly string[] IsoOnly = [FrameworkIso];
    private static readonly string[] GaharOnly = [FrameworkGahar];

    private static readonly (string Value, string En, string Ar, string Fr)[] PatientImpact =
    [
        ("none", "None", "لا يوجد", "Aucun"),
        ("possible", "Possible", "محتمل", "Possible"),
        ("confirmed", "Confirmed", "مؤكد", "Confirmé"),
    ];

    /// <summary>Draft, then review, then approval — for records someone other than the author accepts.</summary>
    private static readonly RegisterStage[] ReviewPipeline =
    [
        new("draft", T("Draft", "مسودة", "Brouillon")),
        new("review", T("Under review", "قيد المراجعة", "En revue")),
        new("approved", T("Approved", "معتمد", "Approuvé")),
    ];

    /// <summary>Opened, then completed — for records that log something that happened.</summary>
    private static readonly RegisterStage[] LogPipeline =
    [
        new("open", T("Open", "مفتوح", "Ouvert")),
        new("completed", T("Completed", "مكتمل", "Terminé")),
    ];

    private static readonly RegisterField Notes =
        new("notes", T("Notes", "ملاحظات", "Remarques"), RegisterFieldType.LongText);

    /// <summary>Every shipped register, in the order they are offered.</summary>
    public static readonly IReadOnlyList<SystemRegister> All =
    [
        new(ExternalDocuments, new RegisterSpec(
            T("External Documents", "الوثائق الخارجية", "Documents externes"),
            "EXD", AllFrameworks,
            [
                Text("issuer", "Issuing body", "الجهة المُصدِرة", "Organisme émetteur", required: true),
                Text("document-number", "Document number", "رقم الوثيقة", "Numéro du document"),
                Text("edition", "Edition / version", "الإصدار", "Édition / version", required: true),
                Date("issue-date", "Issue date", "تاريخ الإصدار", "Date de publication"),
                Text("held-at", "Where it is held", "مكان الحفظ", "Lieu de conservation"),
                Date("last-currency-check", "Last currency check", "آخر تحقق من السريان", "Dernière vérification de validité", required: true),
                Date("next-currency-check", "Next currency check", "التحقق القادم من السريان", "Prochaine vérification de validité", required: true),
                YesNo("is-current", "Still the current edition", "ما زال الإصدار الساري", "Toujours l’édition en vigueur", required: true),
                Notes,
            ],
            ReviewPipeline)),

        new(HazardousMaterials, new RegisterSpec(
            T("Hazardous Materials", "المواد الخطرة", "Matières dangereuses"),
            "HAZ", AllFrameworks,
            [
                Text("location", "Storage location", "مكان التخزين", "Lieu de stockage", required: true),
                Choice("hazard-class", "Hazard class", "فئة الخطورة", "Classe de danger", required: true,
                    ("flammable", "Flammable", "قابل للاشتعال", "Inflammable"),
                    ("corrosive", "Corrosive", "أكّال", "Corrosif"),
                    ("toxic", "Toxic", "سام", "Toxique"),
                    ("oxidising", "Oxidising", "مؤكسد", "Comburant"),
                    ("biological", "Biological", "بيولوجي", "Biologique"),
                    ("radioactive", "Radioactive", "مشع", "Radioactif"),
                    ("compressed-gas", "Compressed gas", "غاز مضغوط", "Gaz comprimé"),
                    ("other", "Other", "أخرى", "Autre")),
                YesNo("sds-available", "Safety data sheet available", "صحيفة بيانات السلامة متاحة", "Fiche de données de sécurité disponible", required: true),
                Date("sds-date", "Safety data sheet date", "تاريخ صحيفة بيانات السلامة", "Date de la fiche de données de sécurité"),
                LongText("storage-requirements", "Storage and handling requirements", "متطلبات التخزين والتداول", "Exigences de stockage et de manipulation"),
                LongText("spill-response", "Spill response", "الاستجابة للانسكاب", "Conduite en cas de déversement"),
                Notes,
            ],
            ReviewPipeline)),

        new(WasteManagement, new RegisterSpec(
            T("Waste Management", "إدارة النفايات", "Gestion des déchets"),
            "WST", AllFrameworks,
            [
                Choice("waste-stream", "Waste stream", "نوع النفايات", "Filière de déchets", required: true,
                    ("infectious", "Infectious", "معدية", "Infectieux"),
                    ("sharps", "Sharps", "أدوات حادة", "Objets piquants et tranchants"),
                    ("chemical", "Chemical", "كيميائية", "Chimique"),
                    ("pharmaceutical", "Pharmaceutical", "دوائية", "Pharmaceutique"),
                    ("radioactive", "Radioactive", "مشعة", "Radioactif"),
                    ("general", "General", "عامة", "Ordinaire")),
                LongText("segregation", "Segregation and containers", "الفرز والحاويات", "Tri et conteneurs", required: true),
                Choice("treatment", "Treatment or disposal route", "طريقة المعالجة أو التخلص", "Traitement ou élimination", required: true,
                    ("autoclave", "Autoclave on site", "تعقيم بالأوتوكلاف في الموقع", "Autoclave sur site"),
                    ("incineration", "Incineration", "حرق", "Incinération"),
                    ("chemical-treatment", "Chemical treatment", "معالجة كيميائية", "Traitement chimique"),
                    ("licensed-contractor", "Licensed contractor", "متعهد مرخّص", "Prestataire agréé"),
                    ("other", "Other", "أخرى", "Autre")),
                Text("contractor", "Contractor", "المتعهد", "Prestataire"),
                Date("contractor-licence-expiry", "Contractor licence expiry", "انتهاء ترخيص المتعهد", "Expiration de l’agrément du prestataire"),
                Text("collection-frequency", "Collection frequency", "تكرار الجمع", "Fréquence de collecte"),
                Notes,
            ],
            ReviewPipeline)),

        new(BiosafetyRiskAssessments, new RegisterSpec(
            T("Biosafety & Biosecurity Risk Assessments", "تقييمات مخاطر السلامة والأمن الحيوي", "Évaluations des risques de biosécurité et de biosûreté"),
            "BIO", WhoAndIso,
            [
                Text("activity", "Activity or procedure", "النشاط أو الإجراء", "Activité ou procédure", required: true),
                Text("agent", "Agent or hazard", "العامل أو مصدر الخطر", "Agent ou danger", required: true),
                Choice("risk-group", "Risk group", "مجموعة الخطورة", "Groupe de risque", required: false,
                    ("rg-1", "Risk group 1", "مجموعة الخطورة 1", "Groupe de risque 1"),
                    ("rg-2", "Risk group 2", "مجموعة الخطورة 2", "Groupe de risque 2"),
                    ("rg-3", "Risk group 3", "مجموعة الخطورة 3", "Groupe de risque 3"),
                    ("rg-4", "Risk group 4", "مجموعة الخطورة 4", "Groupe de risque 4")),
                LongText("controls", "Control measures", "تدابير التحكم", "Mesures de maîtrise", required: true),
                Choice("residual-risk", "Residual risk", "الخطر المتبقي", "Risque résiduel", required: true,
                    ("low", "Low", "منخفض", "Faible"),
                    ("medium", "Medium", "متوسط", "Moyen"),
                    ("high", "High", "مرتفع", "Élevé")),
                Date("review-date", "Next review", "المراجعة القادمة", "Prochaine revue", required: true),
                Notes,
            ],
            ReviewPipeline)),

        new(ContinuityPlans, new RegisterSpec(
            T("Continuity Plans", "خطط استمرارية العمل", "Plans de continuité"),
            "BCP", IsoAndGahar,
            [
                Text("service", "Service or process", "الخدمة أو العملية", "Service ou processus", required: true),
                LongText("scenario", "Disruption scenario", "سيناريو التعطل", "Scénario de perturbation", required: true),
                Number("max-downtime-hours", "Maximum tolerable downtime (hours)", "أقصى مدة توقف مقبولة (ساعات)", "Durée d’interruption maximale tolérable (heures)"),
                LongText("contingency", "Contingency arrangements", "ترتيبات الطوارئ", "Dispositions de secours", required: true),
                Text("backup-provider", "Backup provider or site", "الجهة أو الموقع البديل", "Prestataire ou site de secours"),
                Date("last-tested", "Last tested", "آخر اختبار", "Dernier test"),
                Date("next-test", "Next test", "الاختبار القادم", "Prochain test"),
                Notes,
            ],
            ReviewPipeline)),

        new(PurchaseQualityReviews, new RegisterSpec(
            T("Purchase Quality Reviews", "مراجعات جودة المشتريات", "Revues qualité des achats"),
            "PQR", AllFrameworks,
            [
                Text("supplier", "Supplier", "المورّد", "Fournisseur", required: true),
                Text("item", "Item or service", "الصنف أو الخدمة", "Article ou service", required: true),
                Text("order-ref", "Order reference", "مرجع أمر الشراء", "Référence de commande"),
                Date("received-date", "Date received", "تاريخ الاستلام", "Date de réception", required: true),
                YesNo("meets-specification", "Meets the specification", "مطابق للمواصفات", "Conforme aux spécifications", required: true),
                LongText("issue", "Issue found", "المشكلة المكتشفة", "Problème constaté"),
                LongText("action", "Action taken", "الإجراء المتخذ", "Action entreprise"),
            ],
            LogPipeline)),

        new(ReagentLotAcceptance, new RegisterSpec(
            T("Reagent Lot Acceptance", "قبول تشغيلات الكواشف", "Acceptation des lots de réactifs"),
            "RLA", AllFrameworks,
            [
                Text("reagent", "Reagent or kit", "الكاشف أو العدة", "Réactif ou trousse", required: true),
                Text("manufacturer", "Manufacturer", "الشركة المصنّعة", "Fabricant"),
                Text("lot-number", "Lot number", "رقم التشغيلة", "Numéro de lot", required: true),
                Date("expiry-date", "Expiry date", "تاريخ الانتهاء", "Date de péremption", required: true),
                Date("received-date", "Date received", "تاريخ الاستلام", "Date de réception", required: true),
                Choice("verification", "Verification performed", "التحقق المُجرى", "Vérification réalisée", required: true,
                    ("lot-to-lot", "Lot-to-lot comparison", "مقارنة بين التشغيلات", "Comparaison lot à lot"),
                    ("qc-only", "Quality control only", "ضبط الجودة فقط", "Contrôle de qualité seul"),
                    ("certificate", "Manufacturer certificate", "شهادة الشركة المصنّعة", "Certificat du fabricant")),
                Text("lot-comparison-ref", "Lot comparison reference", "مرجع مقارنة التشغيلات", "Référence de la comparaison de lots"),
                Choice("result", "Decision", "القرار", "Décision", required: true,
                    ("accepted", "Accepted", "مقبول", "Accepté"),
                    ("accepted-with-conditions", "Accepted with conditions", "مقبول بشروط", "Accepté sous conditions"),
                    ("rejected", "Rejected", "مرفوض", "Rejeté")),
                LongText("remarks", "Remarks", "ملاحظات", "Remarques"),
            ],
            LogPipeline)),

        new(ReferralLaboratories, new RegisterSpec(
            T("Referral Laboratories", "المختبرات المرجعية للإحالة", "Laboratoires sous-traitants"),
            "RFL", AllFrameworks,
            [
                Text("laboratory", "Referral laboratory", "مختبر الإحالة", "Laboratoire sous-traitant", required: true),
                LongText("tests-referred", "Examinations referred", "الفحوص المُحالة", "Examens sous-traités", required: true),
                Text("accreditation-body", "Accreditation body", "جهة الاعتماد", "Organisme d’accréditation"),
                Text("accreditation-number", "Accreditation number", "رقم الاعتماد", "Numéro d’accréditation"),
                Date("accreditation-expiry", "Accreditation expiry", "انتهاء الاعتماد", "Expiration de l’accréditation"),
                Text("agreement-ref", "Agreement reference", "مرجع الاتفاقية", "Référence de l’accord"),
                Date("evaluation-date", "Evaluation date", "تاريخ التقييم", "Date d’évaluation", required: true),
                Choice("outcome", "Evaluation outcome", "نتيجة التقييم", "Résultat de l’évaluation", required: true,
                    ("approved", "Approved", "معتمد", "Approuvé"),
                    ("conditional", "Approved with conditions", "معتمد بشروط", "Approuvé sous conditions"),
                    ("not-approved", "Not approved", "غير معتمد", "Non approuvé")),
                Notes,
            ],
            ReviewPipeline)),

        new(ServiceAgreements, new RegisterSpec(
            T("Service Agreements", "اتفاقيات الخدمة", "Contrats de prestation"),
            "SVA", WhoAndIso,
            [
                Text("customer", "Customer or user", "العميل أو المستفيد", "Client ou utilisateur", required: true),
                LongText("services", "Services covered", "الخدمات المشمولة", "Prestations couvertes", required: true),
                Text("turnaround", "Turnaround commitment", "الالتزام بزمن الإنجاز", "Engagement de délai de rendu"),
                Date("effective-date", "Effective date", "تاريخ السريان", "Date d’effet", required: true),
                Date("review-date", "Next review", "المراجعة القادمة", "Prochaine revue", required: true),
                YesNo("deviations-notified", "Deviations notified to the customer", "تم إبلاغ العميل بالانحرافات", "Écarts notifiés au client"),
                Notes,
            ],
            ReviewPipeline)),

        new(Opportunities, new RegisterSpec(
            T("Opportunities for Improvement", "فرص التحسين", "Opportunités d’amélioration"),
            "OPP", IsoOnly,
            [
                LongText("opportunity", "Opportunity", "الفرصة", "Opportunité", required: true),
                Choice("source", "Where it came from", "المصدر", "Origine", required: true,
                    ("management-review", "Management review", "مراجعة الإدارة", "Revue de direction"),
                    ("audit", "Audit", "تدقيق", "Audit"),
                    ("feedback", "Customer or staff feedback", "ملاحظات العملاء أو العاملين", "Retour des clients ou du personnel"),
                    ("context-analysis", "Context analysis", "تحليل السياق", "Analyse du contexte"),
                    ("other", "Other", "أخرى", "Autre")),
                LongText("expected-benefit", "Expected benefit", "الفائدة المتوقعة", "Bénéfice attendu"),
                Choice("decision", "Decision", "القرار", "Décision", required: true,
                    ("pursue", "Pursue", "تنفيذ", "Poursuivre"),
                    ("defer", "Defer", "تأجيل", "Différer"),
                    ("reject", "Not pursued", "عدم التنفيذ", "Ne pas poursuivre")),
                LongText("action", "Action", "الإجراء", "Action"),
                LongText("effectiveness", "Effectiveness check", "التحقق من الفاعلية", "Vérification de l’efficacité"),
            ],
            ReviewPipeline)),

        new(LisValidations, new RegisterSpec(
            T("LIS Validation", "التحقق من صلاحية نظام معلومات المختبر", "Validation du SIL"),
            "LSV", AllFrameworks,
            [
                Text("system", "System", "النظام", "Système", required: true),
                Text("version", "Version", "الإصدار", "Version", required: true),
                Choice("validation-type", "Validation type", "نوع التحقق", "Type de validation", required: true,
                    ("initial", "Before first use", "قبل أول استخدام", "Avant première utilisation"),
                    ("change", "After a change", "بعد تغيير", "Après une modification"),
                    ("periodic", "Periodic", "دوري", "Périodique")),
                LongText("scope", "What was validated", "ما تم التحقق منه", "Périmètre validé", required: true),
                Number("cases-run", "Test cases run", "حالات الاختبار المنفذة", "Cas de test exécutés"),
                Number("cases-passed", "Test cases passed", "حالات الاختبار الناجحة", "Cas de test réussis"),
                Choice("outcome", "Outcome", "النتيجة", "Résultat", required: true,
                    ("fit", "Fit for use", "صالح للاستخدام", "Apte à l’utilisation"),
                    ("fit-with-conditions", "Fit for use with conditions", "صالح للاستخدام بشروط", "Apte sous conditions"),
                    ("not-fit", "Not fit for use", "غير صالح للاستخدام", "Inapte à l’utilisation")),
                Date("go-live-date", "Go-live date", "تاريخ بدء التشغيل", "Date de mise en service"),
                Notes,
            ],
            ReviewPipeline)),

        new(InterfaceVerifications, new RegisterSpec(
            T("Interface Verification", "التحقق من الربط بين الأنظمة", "Vérification des interfaces"),
            "IFV", AllFrameworks,
            [
                Text("interface", "Interface", "واجهة الربط", "Interface", required: true),
                Text("source-system", "Sending system", "النظام المُرسِل", "Système émetteur", required: true),
                Text("target-system", "Receiving system", "النظام المُستقبِل", "Système récepteur", required: true),
                Choice("trigger", "Reason for verification", "سبب التحقق", "Motif de la vérification", required: true,
                    ("new", "New interface", "ربط جديد", "Nouvelle interface"),
                    ("change", "After a change", "بعد تغيير", "Après une modification"),
                    ("periodic", "Periodic", "دوري", "Périodique"),
                    ("after-downtime", "After downtime", "بعد توقف", "Après une interruption")),
                Number("results-checked", "Results checked", "النتائج التي تم فحصها", "Résultats vérifiés", required: true),
                Number("discrepancies", "Discrepancies found", "الاختلافات المكتشفة", "Écarts constatés", required: true),
                Choice("outcome", "Outcome", "النتيجة", "Résultat", required: true,
                    ("verified", "Verified", "تم التحقق", "Vérifiée"),
                    ("failed", "Failed", "فشل", "Échec")),
                LongText("action", "Action taken", "الإجراء المتخذ", "Action entreprise"),
            ],
            LogPipeline)),

        new(OotImpactAssessments, new RegisterSpec(
            T("Out-of-Tolerance Impact Assessments", "تقييمات أثر الخروج عن حدود السماح", "Évaluations d’impact hors tolérance"),
            "OOT", WhoAndIso,
            [
                Text("equipment", "Equipment (name and number)", "الجهاز (الاسم والرقم)", "Équipement (nom et numéro)", required: true),
                Date("event-date", "Date found out of tolerance", "تاريخ اكتشاف الخروج عن الحدود", "Date du constat hors tolérance", required: true),
                LongText("failure", "What was found", "ما تم اكتشافه", "Constat", required: true),
                Date("last-known-good", "Last date known to be in tolerance", "آخر تاريخ معروف ضمن الحدود", "Dernière date connue dans les tolérances"),
                LongText("results-affected", "Results that may be affected", "النتائج التي قد تتأثر", "Résultats susceptibles d’être affectés", required: true),
                Choice("patient-impact", "Impact on patient results", "الأثر على نتائج المرضى", "Impact sur les résultats des patients", required: true, PatientImpact),
                LongText("action", "Action taken", "الإجراء المتخذ", "Action entreprise", required: true),
                YesNo("users-notified", "Users of affected results notified", "تم إبلاغ مستخدمي النتائج المتأثرة", "Utilisateurs des résultats concernés informés"),
            ],
            ReviewPipeline)),

        new(QcExceptions, new RegisterSpec(
            T("QC Exceptions", "استثناءات ضبط الجودة", "Exceptions de contrôle de qualité"),
            "QCX", AllFrameworks,
            [
                Text("analyte", "Examination or analyte", "الفحص أو المُحلَّل", "Examen ou analyte", required: true),
                Text("instrument", "Instrument", "الجهاز", "Instrument"),
                Date("run-date", "Date of the QC run", "تاريخ تشغيل ضبط الجودة", "Date de la série de CQ", required: true),
                Text("rule-violated", "Rule violated", "القاعدة المخالَفة", "Règle enfreinte", required: true),
                YesNo("results-held", "Patient results held", "تم حجز نتائج المرضى", "Résultats des patients retenus", required: true),
                Choice("patient-impact", "Impact on patient results", "الأثر على نتائج المرضى", "Impact sur les résultats des patients", required: true, PatientImpact),
                LongText("root-cause", "Cause", "السبب", "Cause"),
                LongText("corrective-action", "Corrective action", "الإجراء التصحيحي", "Action corrective", required: true),
                Text("released-by", "Results released by", "أفرج عن النتائج", "Résultats libérés par"),
            ],
            ReviewPipeline)),

        new(AlternativeAssessments, new RegisterSpec(
            T("Alternative Assessments", "التقييمات البديلة", "Évaluations alternatives"),
            "ALT", AllFrameworks,
            [
                Text("examination", "Examination", "الفحص", "Examen", required: true),
                LongText("reason", "Why no PT / EQA scheme is used", "سبب عدم استخدام برنامج اختبار كفاءة", "Raison de l’absence de programme d’EEQ", required: true),
                Choice("method", "Method of assessment", "طريقة التقييم", "Méthode d’évaluation", required: true,
                    ("split-sample", "Split sample with another laboratory", "عينة مقسومة مع مختبر آخر", "Échantillon partagé avec un autre laboratoire"),
                    ("reference-material", "Reference material", "مادة مرجعية", "Matériau de référence"),
                    ("inter-instrument", "Comparison between instruments", "مقارنة بين الأجهزة", "Comparaison entre instruments"),
                    ("clinical-correlation", "Clinical correlation", "ارتباط سريري", "Corrélation clinique"),
                    ("other", "Other", "أخرى", "Autre")),
                Date("performed-on", "Date performed", "تاريخ التنفيذ", "Date de réalisation", required: true),
                Text("acceptance-criteria", "Acceptance criteria", "معايير القبول", "Critères d’acceptation", required: true),
                Choice("result", "Result", "النتيجة", "Résultat", required: true,
                    ("acceptable", "Acceptable", "مقبول", "Acceptable"),
                    ("not-acceptable", "Not acceptable", "غير مقبول", "Non acceptable")),
                LongText("action", "Action taken", "الإجراء المتخذ", "Action entreprise"),
            ],
            LogPipeline)),

        new(TraceabilityChains, new RegisterSpec(
            T("Metrological Traceability", "السلسلة المترولوجية للإسناد", "Traçabilité métrologique"),
            "MTC", IsoOnly,
            [
                Text("measurand", "Measurand", "المقدار المقيس", "Mesurande", required: true),
                Text("procedure", "Measurement procedure", "إجراء القياس", "Procédure de mesure", required: true),
                Text("calibrator", "Calibrator", "المعايِر", "Étalon de travail", required: true),
                Text("traceable-to", "Traceable to", "مُسنَد إلى", "Raccordé à", required: true),
                Choice("level", "Highest level reached", "أعلى مستوى إسناد", "Niveau le plus élevé atteint", required: true,
                    ("si-units", "SI units", "وحدات النظام الدولي", "Unités SI"),
                    ("international-conventional", "International conventional reference", "مرجع اصطلاحي دولي", "Référence conventionnelle internationale"),
                    ("manufacturer-standard", "Manufacturer’s standard", "معيار الشركة المصنّعة", "Étalon du fabricant"),
                    ("consensus", "Consensus value", "قيمة توافقية", "Valeur consensuelle")),
                Text("certificate", "Reference certificate", "شهادة المرجع", "Certificat de référence"),
                Text("calibrator-uncertainty", "Uncertainty of the calibrator", "عدم يقين المعايِر", "Incertitude de l’étalon"),
                Date("review-date", "Next review", "المراجعة القادمة", "Prochaine revue"),
            ],
            ReviewPipeline)),

        new(PerformanceAppraisals, new RegisterSpec(
            T("Performance Appraisals", "تقييمات الأداء", "Évaluations de performance"),
            "PAP", GaharOnly,
            [
                Text("staff-member", "Staff member", "الموظف", "Membre du personnel", required: true),
                Text("job-title", "Job title", "المسمى الوظيفي", "Fonction"),
                Date("period-from", "Period from", "الفترة من", "Période du", required: true),
                Date("period-to", "Period to", "الفترة إلى", "Période au", required: true),
                Text("appraiser", "Appraiser", "القائم بالتقييم", "Évaluateur", required: true),
                Choice("rating", "Overall rating", "التقدير العام", "Appréciation globale", required: true,
                    ("exceeds", "Exceeds expectations", "يفوق التوقعات", "Dépasse les attentes"),
                    ("meets", "Meets expectations", "يحقق التوقعات", "Répond aux attentes"),
                    ("partially-meets", "Partially meets expectations", "يحقق التوقعات جزئياً", "Répond partiellement aux attentes"),
                    ("does-not-meet", "Does not meet expectations", "لا يحقق التوقعات", "Ne répond pas aux attentes")),
                LongText("strengths", "Strengths", "نقاط القوة", "Points forts"),
                LongText("development-needs", "Development needs", "احتياجات التطوير", "Besoins de développement"),
                LongText("agreed-actions", "Agreed actions", "الإجراءات المتفق عليها", "Actions convenues"),
                Date("next-appraisal", "Next appraisal", "التقييم القادم", "Prochaine évaluation"),
            ],
            ReviewPipeline,
            Confidential: true)),

        new(StaffingPlans, new RegisterSpec(
            T("Staffing Plans", "خطط القوى العاملة", "Plans d’effectifs"),
            "STP", GaharOnly,
            [
                Text("unit", "Unit or section", "الوحدة أو القسم", "Unité ou section", required: true),
                Text("period", "Planning period", "فترة التخطيط", "Période de planification", required: true),
                LongText("workload-basis", "Workload the plan is based on", "حجم العمل الذي بُنيت عليه الخطة", "Charge de travail de référence", required: true),
                Number("required-staff", "Staff required", "العدد المطلوب", "Effectif requis", required: true),
                Number("available-staff", "Staff available", "العدد المتاح", "Effectif disponible", required: true),
                LongText("gap-action", "Action on any gap", "الإجراء حيال أي عجز", "Action en cas d’écart"),
                Date("review-date", "Next review", "المراجعة القادمة", "Prochaine revue", required: true),
            ],
            ReviewPipeline,
            Confidential: true)),

        new(BudgetReviews, new RegisterSpec(
            T("Budget Oversight", "متابعة الموازنة", "Suivi budgétaire"),
            "BGT", GaharOnly,
            [
                Text("budget-area", "Budget area", "بند الموازنة", "Poste budgétaire", required: true),
                Text("fiscal-period", "Fiscal period", "الفترة المالية", "Période budgétaire", required: true),
                Number("approved-amount", "Approved amount", "المبلغ المعتمد", "Montant approuvé"),
                Number("spent-to-date", "Spent to date", "المصروف حتى تاريخه", "Dépensé à ce jour"),
                LongText("quality-impact", "Effect on quality and safety", "الأثر على الجودة والسلامة", "Effet sur la qualité et la sécurité", required: true),
                Choice("decision", "Decision", "القرار", "Décision", required: true,
                    ("approved", "Approved", "معتمد", "Approuvé"),
                    ("deferred", "Deferred", "مؤجل", "Différé"),
                    ("rejected", "Rejected", "مرفوض", "Rejeté")),
                Notes,
            ],
            ReviewPipeline,
            Confidential: true)),
    ];

    private static RegisterText T(string en, string ar, string fr) => new(en, ar, fr);

    private static RegisterField Text(string key, string en, string ar, string fr, bool required = false) =>
        new(key, T(en, ar, fr), RegisterFieldType.Text, required);

    private static RegisterField LongText(string key, string en, string ar, string fr, bool required = false) =>
        new(key, T(en, ar, fr), RegisterFieldType.LongText, required);

    private static RegisterField Number(string key, string en, string ar, string fr, bool required = false) =>
        new(key, T(en, ar, fr), RegisterFieldType.Number, required);

    private static RegisterField Date(string key, string en, string ar, string fr, bool required = false) =>
        new(key, T(en, ar, fr), RegisterFieldType.Date, required);

    private static RegisterField YesNo(string key, string en, string ar, string fr, bool required = false) =>
        new(key, T(en, ar, fr), RegisterFieldType.YesNo, required);

    private static RegisterField Choice(
        string key, string en, string ar, string fr, bool required,
        params (string Value, string En, string Ar, string Fr)[] choices) =>
        new(key, T(en, ar, fr), RegisterFieldType.Choice, required,
            choices.Select(c => new RegisterChoice(c.Value, T(c.En, c.Ar, c.Fr))).ToArray());
}
