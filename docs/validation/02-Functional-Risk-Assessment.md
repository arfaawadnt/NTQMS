# Functional Risk Assessment (FRA)

| Field | Value |
| ----- | ----- |
| Document ID | FRA-NTQMS-001 |
| System | NT.QMS |
| Version | 1.0 |
| Parent | VMP-NTQMS-001; URS-NTQMS-001 |
| Method | GAMP 5 risk-based assessment (severity × probability × detectability → risk priority → testing rigor) |

---

## 1. Method

For each URS area the risk to patient safety, product quality, and **data integrity** is
assessed. Following GAMP 5 / ICH Q9:

**Step 1 — Risk Class** from **Severity (S)** × **Probability (P)**:

| | P: Low | P: Medium | P: High |
| - | ------ | --------- | ------- |
| **S: High** | Medium | High | High |
| **S: Medium** | Low | Medium | High |
| **S: Low** | Low | Low | Medium |

**Step 2 — Risk Priority** from Risk Class × **Detectability (D)** (Low D = hard to detect =
higher priority):

| Risk Class | D: High | D: Medium | D: Low |
| ---------- | ------- | --------- | ------ |
| High | Medium | High | **High** |
| Medium | Low | Medium | High |
| Low | Low | Low | Medium |

**Step 3 — Testing rigor by Risk Priority:**

| Risk Priority | Rigor | Qualification focus |
| ------------- | ----- | ------------------- |
| **High** | Rigorous, scripted, positive **and** negative tests; independent review | IQ + OQ + PQ |
| **Medium** | Scripted functional tests of primary paths | OQ (+ PQ where workflow) |
| **Low** | Verification by demonstration / existing automated tests | OQ (light) |

S/P/D scale: High / Medium / Low.

---

## 2. Area-Level Risk Assessment

| Area | URS | S | P | D | Risk Priority | Rigor / Qualification |
| ---- | --- | - | - | - | ------------- | --------------------- |
| **Tenant isolation** | URS-008 | High | Med | Low | **HIGH** | IQ (RLS FORCE active) + OQ + PQ; positive+negative+fail-closed |
| **Audit trail immutability & hash chain** | URS-011,012,013,014 | High | Med | Low | **HIGH** | IQ (append-only grants) + OQ + PQ; tamper/gap detection |
| **Electronic signatures (dual component)** | URS-020,021,022,023 | High | Med | Low | **HIGH** | OQ + PQ; positive + negative (bad pw / bad PIN / lockout) |
| **Signed-record / analytical immutability** | URS-041,042 | High | Low | Low | **HIGH** | IQ (trigger + no-DELETE grant) + OQ; DB-level UPDATE/DELETE rejection |
| **Separation of duties (NC + analytical + policy)** | URS-031,039,049 | High | Med | Med | **HIGH** | OQ; negative test (self-verify / self-approve rejected) |
| **Analytical precision statistics & downstream feed (EP05/EP15, MU u(Rw), sigma)** — *added 2026-10-16, REVAL-NTQMS-003* | URS-150…158 | High | Med | Med | **HIGH** | OQ against hand-computed and independently recomputed reference datasets; χ² quantiles pinned to published tables; real-PG CHECK/FK probes; witnessed MU/sigma import with unsigned / foreign-analyte refusals. *Rationale:* a wrong within-lab CV propagates into the uncertainty reported with patient results and into QC-rule selection, and a too-lenient claim verdict would release a method that does not meet its claim. |
| **Menu views: a client is shown the wrong menu** (another client's arrangement, a stale save overwriting a newer one, or a client left unable to reach Users / Roles / Security settings) — *added 2026-12-05, REVAL-NTQMS-004* | URS-161,162,163 | Med | Low | Med | Low–Medium | OQ-MNV-03…07; two-client isolation, stale-revision and always-offered-page cases in `NavigationHandlerTests`, `MenuCustomizationTests`, `MenuViewEndpointTests`. *Rationale:* no regulated record or calculation is affected — the harm is a user not finding a page; every change carries a reason and an audit-trail event and can be reset. |
| **Menu views: a hidden page mistaken for a protected page** — *added 2026-12-05, REVAL-NTQMS-004* | URS-159,162 | Med | Med | Med | Medium | Procedural + documentary: doc 25 Part A states the menu is presentation only; no permission key or check changed (`CommandPolicyTests`, API-surface review). *Rationale:* an administrator who hides a page instead of withdrawing the permission leaves the page reachable by address; access must be governed in Roles. Client onboarding guidance should say so. |
| **Menu views: control-plane operations reachable by a tenant user** — *added 2026-12-05, REVAL-NTQMS-004* | URS-160,161,162,163 | Med | Low | Med | Low–Medium | OQ-MNV-03; `MenuViewEndpointTests.A_tenant_user_cannot_list_views_or_change_any_clients_menu` (403 on all five operations, menu unchanged); endpoint and command both restricted to the platform administrator. |
| **Client naming outside the sidebar** (heading, help, User Manual and PDF, privilege matrix) — *added 2026-12-05, REVAL-NTQMS-004* | URS-164 | Low | Med | High | Low | OQ-MNV-08; Karma specs. *Rationale:* display only; the built-in name is kept in brackets in the PDF and the privilege matrix so records still read against the standard documentation. |
| **Registers: a closed record altered, or a record read back under the wrong definition** — *added 2026-12-06, REVAL-NTQMS-005* | URS-167,168 | High | Low | Low | **HIGH** | OQ-REG-04…06; DBA-witnessed tamper probes (23514) on a closed row; `RegisterRecordIntegrityTests` (real PostgreSQL), `RegisterEngineTests`, `RegisterHandlerTests` (definition-version pinning). *Rationale:* registers hold accreditation evidence (lot acceptance, LIS validation, referral-laboratory evaluation); a silently changed closed record, or old values shown under new field names, would falsify that evidence. Controls: aggregate guard, `frozen_immutability` trigger, record pinned to its definition version. **Closing is not an electronic signature (doc 27 O-5) — QA decides per register.** |
| **Registers: a record accepted with values that do not fit its register** — *added 2026-12-06, REVAL-NTQMS-005* | URS-165,166 | Med | Med | Med | Medium | OQ-REG-02, 03; `RegisterEngineTests` value-domain cases; `RegisterEndpointTests`. *Rationale:* fields are data-defined, so the check is the definition itself — required, type, choice list, length — applied on create and on every edit. Field lists and translations are engineering drafts pending quality review (doc 27 O-1). |
| **Registers: access and tenant isolation** — one permission module for all registers; existing clients not granted it on upgrade — *added 2026-12-06, REVAL-NTQMS-005* | URS-169 | High | Med | Med | **HIGH** | OQ-REG-07; IQ-37 grant review; `RegisterEndpointTests` (role matrix, cross-client 404), `RegisterRecordIntegrityTests` (FORCE RLS). *Rationale:* a shared permission exposes every register to anyone who may see one, so confidential registers were deliberately not shipped (doc 27 O-4); and the upgrade gap (doc 27 O-3) makes the feature unusable for an existing client until the keys are granted. |
| **Registers: menu placement and naming** — *added 2026-12-06, REVAL-NTQMS-005* | URS-170 | Low | Med | High | Low | OQ-REG-01, 08; `RegisterPageParityTests`. *Rationale:* display only; a register left out of a framework view is hidden, not protected, as for every other page (REVAL-NTQMS-004). |
| **Registers: confidential records seen by the wrong staff** (appraisals, staffing, budget) — *added 2026-12-06, REVAL-NTQMS-005 rev 1* | URS-173 | High | Low | Med | **HIGH** | OQ-REG-11; `RegisterHandlerTests` (nine operations refused), `RegisterEndpointTests` (403 `AUTHZ-016`), `RegisterPageParityTests`. *Rationale:* the check sits in the one lookup every register query and command uses, so a new operation inherits it. **Residual:** an evidence file of a confidential record can be downloaded by id by any signed-in user of the client (doc 27 O-13); one permission opens all three confidential registers (O-4). |
| **Registers: evidence and nonconformance link integrity** — *added 2026-12-06, REVAL-NTQMS-005 rev 1* | URS-171,172 | Med | Low | Low | Low–Medium | OQ-REG-09, 10; `RegisterRecordIntegrityTests` (cross-client link → 23503, doubled evidence → 23505). *Rationale:* evidence is a reference to an immutable stored file; the link is a tenant-composite foreign key. Both are frozen with the record when it closes. |
| **Registers: permission grant on upgrade** — *added 2026-12-06, REVAL-NTQMS-005 rev 1* | URS-174 | Med | Med | Med | Medium | IQ-38, OQ-REG-12; `RegisterGrantMigrationTests`. *Rationale:* a data migration written in SQL repeats role grants defined in code; the test pins the two together. A wrong grant would either hide the feature from an existing client or give a role more than a new client's role has. Verified only on a simulated upgrade. |
| **Registers: a follow-up record raised against the wrong or a non-existent source** (out-of-tolerance, QC exception, alternative assessment, traceability) — *added 2026-12-06, REVAL-NTQMS-005 rev 1; revised rev 2* | URS-176,177 | Med | Low | High | Low | Rev 2: the source is chosen from this client's records and checked on the server (REG-049/050/051); kind and wholeness are CHECK constraints; the record and the source's own page show the link. `RegisterSourceTests`, `RegisterSourceLinkTests`, `RegisterEndpointTests`; IQ-39, OQ-REG-13, 14. Residual: the source is not a foreign key and cannot be changed after creation (doc 27 O-16, O-17). |
| **Observation audits: a wrong compliance figure** — counts that cannot be true, a voided audit still counted, percentages averaged instead of summed, or rounding that differs between screens — *added 2026-12-06, REVAL-NTQMS-006* | URS-179,180,181 | High | Low | Med | Medium | OQ-OBS-02…05; `ObservationAuditTests` (counting rules, rounding 6.25 → 6.3, absent percentage), `ObservationAuditHandlerTests.Compliance_is_summed_…`, `ObservationAuditIntegrityTests` (database refuses impossible counts, 23514). *Rationale:* the figure is reported to accreditation surveyors and drives improvement work; it is always compliant ÷ opportunities of summed counts, by one rounding rule in one function. **Residual:** units are free text, so one unit spelt two ways is reported as two (doc 29 O-3); tools and criteria are engineering drafts pending clinical review (O-2). |
| **Observation audits: the indicator shows a number the audits do not support** — *added 2026-12-06, REVAL-NTQMS-006* | URS-182 | Med | Med | Med | Medium | OQ-OBS-06; `ObservationAuditHandlerTests.An_indicator_…` (period boundaries, one unit, voided left out, no audits → IND-021, no view permission → AUTHZ-017); `CommandHandlerScopeTests` (the indicator handler only reads the audits). *Rationale:* the feed removes retyping, the usual source of a wrong governed number. **Residual:** it is a user action taken once per period — an audit recorded or voided afterwards does not change the measurement (O-5); the indicator's rate factor and subject are not checked against the tool (O-6). |
| **Observation audits: access, tenant isolation and upgrade grant** — *added 2026-12-06, REVAL-NTQMS-006* | URS-183 | Med | Low | Med | Low–Medium | IQ-40, OQ-OBS-07; `ObservationAuditEndpointTests.Permissions_decide_…`, `ObservationAuditIntegrityTests` (FORCE RLS on both tables), `ObservationAuditHandlerTests.The_upgrade_grant_matches_…`. *Rationale:* audits hold counts only — no patient and no observed member of staff — so exposure is of performance figures, not personal data; the external auditor may read them (O-8). The upgrade grant was verified only on a throwaway database (O-10). |
| **Reason for change** | URS-015,037 | High | Med | Med | **HIGH** | OQ; delete-without-reason rejected; QC target reason enforced |
| **Access control / RBAC** | URS-005,006 | High | Med | Med | **HIGH** | OQ; role matrix positive+negative; live session revocation |
| **Authentication hardening** | URS-001,002,003,004,007 | High | Med | Med | High | OQ; policy, lockout, MFA |
| **Security event logging** | URS-016,019 | Med | Med | Med | Medium | OQ |
| **Document control lifecycle** | URS-025,026,027 | Med | Med | Med | Medium | OQ + PQ (draft→publish→acknowledge) |
| **Document acknowledgement / controlled copy** | URS-028,029 | Med | Low | Med | Low–Medium | OQ |
| **NC / CAPA lifecycle & event types** | URS-030,032,033,034 | Med | Med | Med | Medium | OQ + PQ (raise→CAPA→close) |
| **QC / Westgard evaluation** | URS-035,036,037 | High | Med | Med | High | OQ + PQ (QC run→verdict→sign-off) |
| **Method-validation studies** | URS-038,040 | Med | Med | Med | Medium | OQ (per study type; sign-off) |
| **Records retention & archival** | URS-043,044,045,046 | Med | Med | Med | Medium | OQ; snapshot mandatory, legal hold blocks disposal |
| **Governance (change/risk/policy/supplier/reviews)** | URS-047,048,049,050,051,052 | Med | Low | Med | Low–Medium | OQ |
| **Backup / DR** | URS-053,054,055 | High | Low | Med | Medium–High | IQ (config) + periodic restore-drill (PQ-style) |
| **HQMS: anonymous-report identity suppression** (delta, REVAL-NTQMS-002) | URS-135 | High | Med | Low | **HIGH** | OQ-HQMS-02; DBA-witnessed row/ledger inspection; `AnonymousSuppressionTests` |
| **HQMS: clinical rate integrity (falls/HAI/mortality)** — rejected-case exclusion, ADT denominator, no fabricated zero | URS-136,137,138,146 | High | Med | Med | **HIGH** | OQ-HQMS-05…07, 15; hand-recomputation (PQ-HQMS-01); rates + denominator suites |
| **HQMS: point-of-care privilege answer** — lapsed appointment must answer false | URS-143 | High | Low | Low | **HIGH** | OQ-HQMS-12; `PractitionerTests` boundary facts |
| **HQMS: signed/frozen clinical records** (closed incidents, approved minutes, survey responses) | URS-135,141,142 | High | Low | Low | **HIGH** | IQ-33/34 + DBA-witnessed tamper probes (23514); immutability suites |
| **HQMS: ADT feed integrity** — store-first inbox, idempotency, patient-mismatch refusal, ingest/config permission split | URS-146 | High | Med | Med | **HIGH** | OQ-HQMS-15; `AdtInboxTests`, `IngestAdtEventTests`; **retention/PHI ADR for raw payloads OPEN (audit M-12) — close before PHI-bearing feeds connect** |
| **HQMS: committee governance evidence** (member-only quorum, disbanded refusal) | URS-141 | Med | Med | Med | Medium | OQ-HQMS-10; committee suites + unique-index probes |
| **HQMS: training currency & reproducible pass marks** | URS-145 | Med | Med | Med | Medium | OQ-HQMS-14; training suites |
| **HQMS: access governance for clinical registries** (explicit seeded grants, External-Auditor exclusion) | URS-148 | High | Med | Med | **HIGH** | OQ-HQMS-04; role-matrix suites; release-note grant review (IQ-35) |

---

## 3. High-Risk GxP Functions — Detailed Rationale

These functions receive the most rigorous, independently reviewed testing (positive and
negative), because a failure is both **severe** (data-integrity / Part 11 breach) and
**hard to detect** at the point of use:

1. **Audit-trail immutability & hash chain (URS-011–014).** The audit trail is the primary
   evidence of data integrity. Silent corruption or a gap would be undetectable to an
   operator. Controls: SHA-256 per-tenant hash chain (`LedgerHash.Compute`), append-only DB
   grants (no UPDATE/DELETE for `qams_app`), on-demand chain verification. Must be verified
   by both demonstrating capture and attempting/observing tamper detection.

2. **Electronic signatures (URS-020–023).** Directly implements Part 11 subpart C. Requires
   both components (`ESignatureService` verifies password **and** PIN). Negative testing is
   mandatory: wrong password → SIG-002, wrong/missing PIN → SIG-001, repeated failure →
   lockout SIG-003, each logged (ESIGN_FAILED / ESIGN_LOCKED).

3. **Tenant isolation (URS-008).** In a multi-tenant SaaS, cross-tenant leakage is a
   catastrophic confidentiality/integrity failure and is invisible to a single-tenant user.
   Controls: PostgreSQL RLS `ENABLE`+`FORCE`, GUC set per connection, fail-closed when
   tenant is nil, `qams_app` is `NOBYPASSRLS`. Verified positive (own rows visible), negative
   (other-tenant rows hidden even to the owning role), and fail-closed.

4. **Signed-record / analytical immutability (URS-041,042).** After sign-off, records must
   not change. Controls: `qams.reject_frozen_mutation()` BEFORE UPDATE/DELETE trigger on 12
   analytical roots + approved uncertainty budgets; runtime role holds no DELETE grant. Must
   be verified at the database layer (raw UPDATE/DELETE rejected).

5. **Separation of duties (URS-031,039,049).** Prevents a single actor from
   authoring-and-approving. Controls: `Nonconformance.Verify` throws SOD-CAPA-002 when actor
   == raiser; `AggregateRoot.EnsureSignerIsNotPreparer` guards 14 analytical sign-offs and
   quality-policy approval. Negative testing (self-action rejected) is the key evidence.

6. **Reason for change (URS-015,037).** Part 11 §11.10(e) requires the reason for change to
   be captured. Controls: `X-Change-Reason` header enforced by `ChangeReasonMiddleware` on
   every DELETE (400 if absent), stamped into `FieldChangeRecord.Reason`; QC target changes
   require a reason and are effective-dated.

7. **Re-opening a closed nonconformance (URS-129).** A closed NC is a terminal quality record;
   re-opening it without accountability would let corrective-action history be reset silently
   (S high, P low, D medium — the act is visible in the workflow but its *justification* could be
   lost). Controls: `Nonconformance.Reopen` is a guarded transition (NC-023 refuses any state but
   Closed) requiring a **mandatory reason** (NC-024) and an **electronic signature** — both Part 11
   §11.200(a)(1) components — minted **before** the state changes, with the reason bound into the
   signature meaning and an immutable `NcReopened` event in the audit trail. Re-open reuses the
   `nc.sign` privilege. NC is deliberately **not** in the `reject_frozen_mutation` trigger set
   (hazard #4): unlike a signed analytical record, a nonconformance has a legitimate reasoned
   re-open path, so the transition is an audited state change, not an immutability breach. Negative
   testing (wrong PIN / wrong state leave no signature) is the key evidence
   (`ReopenNcSigningTests`, `NonconformanceTests`).

---

## 4. Risk Controls Already Verified in Development (evidence pointers)

The remediation program (F-01…F-18) implemented and unit/integration-tested the high-risk
controls above. These are development-phase evidence and are cited in the RTM; they do **not**
replace formal executed OQ/PQ:

- RLS isolation / fail-closed / bypass / WITH-CHECK — `tests/NT.QAMS.IntegrationTests/RlsTenantIsolationTests.cs` (real PostgreSQL).
- Signed-record UPDATE/DELETE rejection — `tests/NT.QAMS.IntegrationTests/SignedRecordImmutabilityTests.cs`.
- SoD (NC verify, analytical sign-off) — `AnalyticalSodTests.cs`, `NonconformanceTests.cs`.
- Reason-for-change stamping — `tests/NT.QAMS.WebApi.FunctionalTests/FieldChangeInterceptorTests.cs`.
- Hardening controls — see VSR §2 (F-01…F-18).
