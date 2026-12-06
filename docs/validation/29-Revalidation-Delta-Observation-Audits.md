# CSV Re-Validation Delta — Observation Audits

| Field | Value |
| ----- | ----- |
| Document ID | REVAL-NTQMS-006 (2026-12-06) |
| System | NT.QAMS — Observation Audits (new module), Quality Indicators (one new command), Navigation, Roles |
| Baseline validated version | 1.0 (docs 00–05) + REVAL-NTQMS-001…005 (docs 06, 20, 23, 25, 27) |
| Scope of this delta | First part of the GAHAR pack (plan phase B-III, item B-5). A new **Observation Audits** module: an observer counts, per criterion of a shipped tool, how often the criterion applied (**opportunities**) and how often it was met (**compliant**) in one unit on one day. Five tools ship: Hand hygiene, Patient identification, Infection-control practice, High-alert medication, Informed consent. Compliance is reported by unit and month and by criterion; a period's figures can be recorded as a measurement of a quality indicator. **Not in this delta:** the GAHAR safety-requirements tracker (O-1) and the other B-III items (tracers, medication safety, clinical audit, outbreak investigation, personnel file). |
| Parent | VMP-NTQMS-001; URS-NTQMS-001; RTM-NTQMS-001; QP-NTQMS-001; VSR-NTQMS-001; REVAL-NTQMS-001…005 |
| Status | **DRAFT for QA execution.** Engineering-prepared traceability + qualification templates; **QA owns, executes, witnesses, and signs.** Nothing here closes DOC-001. |

> **How to use this document.** Same convention as REVAL-NTQMS-001…005: a *delta* package adding
> requirements `URS-178`…`URS-183`, one IQ check, operational cases, and a VSR addendum. The
> engineering run is recorded in `verification-log.md` (2026-12-06) and the observed output in OQ
> record doc 30. Every execution cell is a **template** until QA executes it.

**Signature block (per executed protocol section):**

| Activity | Name | Signature | Date |
| -------- | ---- | --------- | ---- |
| Prepared by (Engineering) | | | |
| Executed by | | | |
| Reviewed by (QA) | | | |
| Approved by (System Owner) | | | |

---

## Part A — Requirements Traceability Matrix (RTM) delta

Terminology: a **tool** is one thing that is observed (for example Hand hygiene). A **criterion**
is one line of a tool (for example "Before touching a patient"). An **opportunity** is one time a
criterion applied while observing; it is **compliant** when the criterion was met. An **audit** is
one observation session with one tool in one unit on one day.

**Calculation.** Compliance % = compliant ÷ opportunities × 100, to one decimal place, a half
rounding away from zero (6.25 → 6.3). Totals for a unit, a month or a criterion are the sums of the
counts of the recorded audits — never an average of percentages. Where nothing was observed the
percentage is absent, not zero.

**What is not stored.** No patient and no observed member of staff is identified: an audit holds
the unit, the date, the observer, the counts and an optional note.

| URS | Requirement (delta) | Design element(s) | Verification | Status |
| --- | ------------------- | ----------------- | ------------ | ------ |
| URS-178 | The platform shall ship the observation **tools** and their criteria: Hand hygiene (5 criteria), Patient identification (5), Infection-control practice (6), High-alert medication (5), Informed consent (6). Tools are the same for every client; each tool and criterion has a stable code and a name in **English, Arabic and French**. | `ObservationToolCatalog`; `GET /api/observation-audits/tools`; i18n keys `obs.tool.*`, `obs.crit.*` | `ObservationAuditTests.Every_shipped_tool_…`; `ObservationAuditEndpointTests.Audits_are_recorded_…`; OQ-OBS-01 | Template |
| URS-179 | A user with the create permission shall record an audit: tool, unit, date observed, and for each criterion the opportunities and the compliant count, with an optional note. The audit shall be refused when the unit is empty (OBS-001), the date is later than tomorrow by the server's UTC calendar (OBS-002), a criterion is not of the tool or is given twice (OBS-003), a count is negative, above 100 000, or compliant exceeds opportunities (OBS-004), or no opportunity is recorded at all (OBS-005). A criterion with no opportunity is not stored. Each audit takes the next number `OBS-<year>-<nnnn>` of the client and keeps who recorded it. The database itself shall refuse counts that break the rule. | `ObservationAudit.Record`; `RecordObservationAuditHandler`; `POST /api/observation-audits`; constraints `ck_observation_audit_counts`, `ck_observation_line_counts` | `ObservationAuditTests`; `ObservationAuditHandlerTests`; `ObservationAuditIntegrityTests`; `ObservationAuditEndpointTests.Impossible_counts_…`; OQ-OBS-02, OQ-OBS-03 | Template |
| URS-180 | A recorded audit shall not be edited. A user with the void permission shall void it with a reason (OBS-010); a voided audit stays readable with its counts and reason, cannot be voided again (OBS-011), and is left out of every figure. | `ObservationAudit.Void`; `VoidObservationAuditHandler`; `POST /api/observation-audits/{id}/void`; constraint `ck_observation_audit_status_domain` | `ObservationAuditTests.Voiding_…`; `ObservationAuditHandlerTests`; `ObservationAuditEndpointTests`; OQ-OBS-04 | Template |
| URS-181 | For a tool, the system shall show compliance over the last twelve calendar months including the current one: the overall figure, one row per unit and month (audits, opportunities, compliant, %), and one row per criterion of the tool. Voided audits and other tools' audits are left out. Rounding and the absent percentage follow "Calculation" above. | `GetObservationComplianceHandler`; `ObservationAudit.Percent`; `GET /api/observation-audits/compliance` | `ObservationAuditHandlerTests.Compliance_is_summed_…`; `ObservationAuditTests.A_percentage_is_absent_…`; OQ-OBS-05 | Template |
| URS-182 | A user who may record indicator measurements **and** view observation audits shall record a measurement of a quality indicator from a tool's audits, for all units or one unit: numerator = compliant, denominator = opportunities, of the recorded audits dated within the indicator's own period (week, month, quarter or year) that contains the chosen date. The measurement note shall name the tool, the number of audits and the unit. No measurement is made when the period has no audits (IND-021), when the indicator already has a measurement for the period (IND-016), or when the user may not view observation audits (AUTHZ-017). | `RecordMeasurementFromObservationsHandler`; `QualityIndicator.NextPeriod`; `POST /api/indicators/{id}/measurements/from-observations` | `ObservationAuditHandlerTests.An_indicator_…` (3); `ObservationAuditEndpointTests.An_indicator_takes_the_month_…`; `CommandHandlerScopeTests`; OQ-OBS-06 | Template |
| URS-183 | Access shall be governed by a permission module `observation-audits` with the actions view, create and void, and each client's audits shall be isolated by row-level security. Built-in roles: Tenant Administrator and Quality Manager — all three; Department Head and Analyst — view and create; External Auditor — view. Existing clients' built-in roles shall receive the same permissions once, on upgrade. The page shall sit under Clinical Governance in the NT Standard view and under Infection Prevention & Control in the GAHAR view, and shall not be offered in the WHO and ISO laboratory views. | `PermissionCatalog.ObservationAudits`; `SystemRoleCatalog`; migrations `AddObservationAudits`, `GrantObservationAuditPermissions`; `PageCatalog`, `SystemMenuViewCatalog` | `ObservationAuditHandlerTests.The_upgrade_grant_matches_…`; `ObservationAuditEndpointTests.Permissions_decide_…`; `ObservationAuditIntegrityTests.Both_observation_tables_…`; `PageCatalogueParityTests`; OQ-OBS-07 | Template |

**Records and Part 11.** An observation audit is a quality record without an electronic signature.
Its integrity rests on: no edit path, a mandatory reason on void, database CHECK constraints on the
counts and the status, row-level security, and the standard audit trail of created and modified
rows. There is no segregation-of-duties rule: the person who recorded an audit may void it if they
hold `observation-audits.void`.

### Open points carried by this delta (not closed by engineering)

| # | Point | Owner |
| - | ----- | ----- |
| O-1 | **The GAHAR safety-requirements (GSR) tracker is not built.** The plan lists it with the observation audits, but it is a different record — a list of requirements, each with an owner and a monthly status — and its content must come from the current GAHAR handbook, which engineering has not been given. | Quality / product owner — supply the requirement list; engineering to build |
| O-2 | The five tools, their criteria and every Arabic and French name were drafted by engineering from general practice (the hand-hygiene criteria are the five moments). They have not been checked against the current GAHAR handbook or reviewed by a clinical or native-language reviewer. A criterion code cannot be renamed or removed after release, only added. | Quality / product owner — review before first clinical use |
| O-3 | The unit is free text, and figures are grouped by its exact spelling: "ICU" and "Icu" are two units. The entry form suggests units already used with the tool. Units are not tied to the organisation's departments. | Product owner — decide whether the unit must be chosen from the department list |
| O-4 | An audit may be dated up to one day after the server's UTC date, so that a client east of UTC can record on its own calendar day. A date two or more days ahead is refused. | Accepted design — QA to confirm |
| O-5 | The indicator feed is a user action, not automatic: someone presses "Send to indicator" once per period. An audit recorded or voided after the period was sent does not change the indicator's measurement (indicator measurements are never recomputed — existing rule). | Product owner — decide whether an automatic monthly feed is wanted |
| O-6 | The feed does not check that the chosen indicator is a percentage (rate factor 100) or that it is about the same subject as the tool; the screen says to choose a percentage indicator. | Engineering backlog if misuse is seen |
| O-7 | Placement in the views (GAHAR: Infection Prevention & Control; not offered in WHO and ISO) is engineering's reading. Patient identification, high-alert medication and consent audits are not infection-control subjects, but the module is one page. | Quality / product owner |
| O-8 | The External Auditor role can read observation audits. They hold counts only, no patient detail, unlike the clinical registries that role is denied. | Quality / product owner — confirm |
| O-9 | Not built: export of audits, a chart of the monthly trend on this page (the indicator's own chart shows it once fed), per-observer analysis, a compliance target per tool. | Engineering backlog |
| O-10 | The upgrade grant was exercised only on a throwaway database (doc 30), never against a copy of a real client database. | QA — IQ-40 on the qualified environment |

---

## Part B — Installation Qualification (IQ) delta

| IQ | Check | Expected |
| -- | ----- | -------- |
| IQ-40 | After applying `20261206094553_AddObservationAudits` and `20261206094640_GrantObservationAuditPermissions`, confirm from the catalogue: tables `qams.observation_audit` and `qams.observation_line`, each with `relrowsecurity` and `relforcerowsecurity` true and a `tenant_isolation` policy; constraints `ck_observation_audit_status_domain`, `ck_observation_audit_counts`, `ck_observation_line_counts` (all validated) and `fk_observation_line_audit`; unique indexes `ux_observation_audit_tenant_id_audit_ref` and `ux_observation_line_tenant_audit_criterion`; index `ix_observation_audit_tenant_id_tool_code_observed_on`. On a database with clients created before this release, each built-in role holds the `observation-audits.*` keys listed in URS-183. Re-run the RLS-parity and identifier-length queries of IQ-37. | All present; zero RLS-parity violations; no identifier over 62 characters; per-role keys equal those of a newly provisioned client. |

## Part C — Operational Qualification (OQ) delta

Evidence-engine suites: `ObservationAuditTests` (domain); `ObservationAuditHandlerTests`
(application); `ModuleBoundaryTests`, `CommandHandlerScopeTests`, `CommandPolicyTests`,
`PageCatalogueParityTests` (architecture); `ObservationAuditIntegrityTests` (real PostgreSQL);
`ObservationAuditEndpointTests`, `ApiSurfaceSnapshotTests` (functional, real pipeline); Karma
`observation-audits.facade.spec.ts`.

| OQ | Case (witnessed) | Acceptance |
| -- | ---------------- | ---------- |
| OQ-OBS-01 | Sign in as a client administrator on the GAHAR view; open Observation Audits; open the tool list; switch to Arabic and French. | The page is under Infection Prevention & Control; five tools are offered; tool and criterion names appear in the chosen language with no raw key text; the layout is right-to-left in Arabic. |
| OQ-OBS-02 | With Hand hygiene chosen, press Record audit. Leave the unit empty; enter compliant above opportunities on one criterion; leave every criterion at zero. Then enter unit "ICU", today's date, 12 / 9 on the first criterion and 9 / 8 on the fourth, and save. | Save is disabled, with the counting message, until the unit is given and the counts are possible; the audit is created with number `OBS-<year>-<nnnn>`; it appears in the list with 21 opportunities, 17 compliant, 81.0 %; opening it shows only the two criteria observed and the observer's name. |
| OQ-OBS-03 | By API: record an audit with compliant above opportunities; dated three days ahead; with a criterion of another tool; with an unknown tool. DBA: attempt to set `compliant` above `opportunities` on a stored audit and on a stored line. | 422 `OBS-004`; 422 `OBS-002`; 422 `OBS-003`; 404 `OBS-404`; both database statements rejected with `check_violation` (23514). No audit is created. |
| OQ-OBS-04 | Open a recorded audit; try to void it with no reason; void it with a reason; open it again. By API, void it a second time. Look for any way to edit an audit. | No void without a reason; after voiding the audit shows Voided and the reason and offers no further action; the second void is refused 409 `OBS-011`; there is no edit control and no update endpoint. |
| OQ-OBS-05 | Record, for Hand hygiene: ICU 20 / 15 and ICU 10 / 9 in one month; Ward 3 40 / 22 in the next; one further audit that is then voided; one audit with another tool. Read the page. | Rows: ICU first month 2 audits 30 / 24 = 80.0 %; Ward 3 second month 40 / 22 = 55.0 %; overall 70 / 46 = 65.7 %; the voided audit and the other tool's audit change no figure; a criterion never observed shows a dash, not 0 %. |
| OQ-OBS-06 | Define a monthly percentage indicator (rate factor 100). On Observation Audits press Send to indicator, choose it, a date in a month with audits, all units; send. Open the indicator. Send the same month again; send a month with no audits; repeat as a user who holds `indicators.create` but not `observation-audits.view` (API). | The indicator has one measurement for that month with numerator = compliant, denominator = opportunities, value = the page's overall figure for that month, and a note naming the tool and the number of audits; the second send is refused `IND-016`; the empty month `IND-021`; the user without the view permission 403 `AUTHZ-017`. |
| OQ-OBS-07 | As an Analyst: record an audit, try to void it. As an External Auditor: read the page, try to record. As a user of a second client: open the page and request the first client's audit by id. On clients using the WHO and ISO views: look for the page in the sidebar. On a database upgraded from before this release: sign in as an existing client's Analyst. | Analyst records; no void control and the API returns 403; the auditor reads and recording is 403; the second client sees no audits and gets 404; the page is not in the WHO or ISO sidebar; the existing client's Analyst is offered the page and can record. |

## Part D — Performance Qualification (PQ) delta

None — the compliance view reads one tool's audits of twelve months over the index
`(tenant_id, tool_code, observed_on)`; the list is paged (page size clamped to 200).

## Part E — Validation Summary Report (VSR) addendum

NT.QAMS gains observation audits: five shipped tools whose criteria are counted as opportunities
and compliant observations per unit and day, compliance reported by unit, month and criterion from
the sums of those counts, and a user action that records a period's figures as a measurement of a
quality indicator so the governed number is the audited number. An audit is never edited; a wrong
one is voided with a reason and leaves every figure. No patient or member of staff is identified.
Access is governed by a new permission module with tenant isolation by row-level security, and the
database refuses counts that could not have been observed. Engineering verification is recorded in
doc 30. QA execution of IQ-40 and OQ-OBS-01…07 on a qualified environment remains open, as do the
open points O-1…O-10 — in particular the clinical review of the tools and criteria (O-2) and the
GAHAR safety-requirements tracker, which is not built (O-1). DOC-001 and SEC-001 are unaffected.

## Part F — Execution checklist for QA

- [ ] IQ-40 executed on the qualified environment, including the per-role comparison on a database upgraded from a real pre-release copy (O-10).
- [ ] OQ-OBS-01…07 executed and witnessed; screenshots attached, including Arabic (RTL).
- [ ] O-2 reviewed: tools, criteria, Arabic and French names confirmed or corrected against the current GAHAR handbook.
- [ ] O-1 decided: the safety-requirements list supplied, or the tracker dropped from scope.
- [ ] O-3, O-5, O-7, O-8 decided.
- [ ] FRA rows "Observation audits" (doc 02) reviewed.
- [ ] Doc 30 reviewed and signed.

**Environment caveat.** The integration and real-database functional suites need a migrated
PostgreSQL. They **skip rather than fail** when none is reachable — so a green local run without
a database proves less than the count suggests. Read the skip count, not only the pass count.
