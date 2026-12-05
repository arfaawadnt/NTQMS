# CSV Re-Validation Delta — Register Engine and the First Twelve Registers

| Field | Value |
| ----- | ----- |
| Document ID | REVAL-NTQMS-005 (rev 0 — 2026-12-06) |
| System | NT.QAMS — Registers (new module), Navigation (page catalogue and menu views), Roles |
| Baseline validated version | 1.0 (docs 00–05) + REVAL-NTQMS-001…004 (docs 06, 20, 23, 25) |
| Scope of this delta | A configurable **register engine**: one module serves the small quality registers that do not justify a module each. A register is a versioned description — name, fields, stages, record-number prefix — in English, Arabic and French; a record holds the register's field values and moves through its stages to closure. Twelve registers ship on it: External Documents, Hazardous Materials, Waste Management, Biosafety & Biosecurity Risk Assessments, Continuity Plans, Purchase Quality Reviews, Reagent Lot Acceptance, Referral Laboratories, Service Agreements, Opportunities for Improvement, LIS Validation, Interface Verification. Commits `c05968a` (engine and API) and `8fcf2a8` (screens and menu placement) on `origin/dev`; migration `20261205213532_AddRegisterEngine`. **Not deployed to production.** |
| Parent | VMP-NTQMS-001; URS-NTQMS-001; RTM-NTQMS-001; QP-NTQMS-001; VSR-NTQMS-001; REVAL-NTQMS-001…004 |
| Status | **DRAFT for QA execution.** Engineering-prepared traceability + qualification templates; **QA owns, executes, witnesses, and signs.** Nothing here closes DOC-001. |

> **How to use this document.** Same convention as REVAL-NTQMS-001…004: a *delta* package adding
> requirements `URS-165`…`URS-170`, one IQ check, operational cases, and a VSR addendum. The
> engineering run is recorded in `verification-log.md` (2026-12-06) and the observed output in OQ
> record doc 28. Every execution cell is a **template** until QA executes it.

**Signature block (per executed protocol section):**

| Activity | Name | Signature | Date |
| -------- | ---- | --------- | ---- |
| Prepared by (Engineering) | | | |
| Executed by | | | |
| Reviewed by (QA) | | | |
| Approved by (System Owner) | | | |

---

## Part A — Requirements Traceability Matrix (RTM) delta

Terminology: a **register** is one kind of small quality record (for example Reagent Lot
Acceptance). A **definition** is one version of a register's description. A **record** is one entry
in a register. A **stage** is a step of a register's pipeline; the last stage closes the record.

**Out of scope by decision.** No register holds a stock quantity: NT.QMS is not an inventory
system. Reagent Lot Acceptance records the quality decision on a lot, not how much of it is on the
shelf. Result reporting stays in the LIS.

| URS | Requirement (delta) | Design element(s) | Verification | Status |
| --- | ------------------- | ----------------- | ------------ | ------ |
| URS-165 | The platform shall ship registers as **definitions**: a code, a name, a record-number prefix, the fields of a record (one line of text, free text, number, date, choice from a list, yes / no; each optional or required) and an ordered series of at least two stages — every name in **English, Arabic and French**. A definition shall be refused when its code, prefix, field keys, choice lists, stages or names are malformed, duplicated or missing a language (REG-001…012). Definitions shall be stored at start-up; a definition that a release has changed shall be stored as a **new version** and the stored one left unchanged. No shipped register shall hold a stock quantity. | `RegisterDefinition`, `RegisterSpec`, `RegisterField`, `RegisterStage`, `RegisterText` (`Domain/Registers/RegisterDefinition.cs`); `SystemRegisterCatalog` (12 registers, prefixes EXD HAZ WST BIO BCP PQR RLA RFL SVA OPP LSV IFV); `SystemRegisters.SeedAsync` + `StartupSeeding.SeedSystemRegistersAsync`; table `saas.register_definition` (`ux_register_definition_code_version`, description as jsonb) | AUTO `RegisterEngineTests` (every shipped register is valid with its own code and prefix; no stock-quantity field; refusals REG-001…011), `RegisterHandlerTests` (seeding stores each register once; a changed register gets version 2 and version 1 is untouched); IQ-37; OQ-REG-01 | Template |
| URS-166 | A user shall capture a record in a register with a title, the register's field values, and optionally an owner and a due date. The values shall be checked against the definition: an unknown field (REG-020), a missing required field (REG-021), a non-number (REG-022), a date not written `yyyy-MM-dd` (REG-023), a value outside a choice list (REG-024), a yes / no other than true / false (REG-025) and over-long text (REG-026) are refused, with the field named in the message. Each record shall get a number from the register's prefix, unique per client; a refused record shall draw no number. Values are stored trimmed, with empty fields dropped. An open record may be edited under the same checks. | `RegisterDefinition.Normalize`; `RegisterRecord.Create` / `Update` (REG-030, REG-032); `CreateRegisterRecordCommand`, `UpdateRegisterRecordCommand` + validators; `IReferenceNumberGenerator`; table `qams.register_record` (`field_values` jsonb, `ux_register_record_tenant_id_record_ref`); `POST /api/registers/{code}/records`, `PUT /api/register-records/{id}`; SPA `register-list.component.ts`, `register-fields.component.ts` | AUTO `RegisterEngineTests` (values normalised; each misfit refused; required and length limits; edit replaces content and a refused edit changes nothing), `RegisterHandlerTests` (numbered from the prefix; a refused record draws no number), `RegisterEndpointTests` (REG-021 / REG-023 over HTTP, unknown register 404), `RegisterRecordIntegrityTests` (duplicate number → 23505 on real PostgreSQL); Karma `registers.facade.spec.ts` (controls per field, required gate, empty sent as null); OQ-REG-02, OQ-REG-03 | Template |
| URS-167 | A record shall move through its register's stages **one at a time**. It may be sent back one stage only with a comment (REG-034, REG-035). The move into the last stage is a separate act, **Close**, permitted only from the stage before last (REG-033, REG-036). An open record may be **voided** with a mandatory reason (REG-038). Every move shall be kept as history with who made it, when, and any comment; a move with no identified user is refused (REG-040). | `RegisterRecord.Advance` / `SendBack` / `Close` / `Void`, `RegisterStageChange`; commands `AdvanceRegisterRecordCommand`, `SendBackRegisterRecordCommand`, `CloseRegisterRecordCommand`, `VoidRegisterRecordCommand` + validators; table `qams.register_stage_change`; `POST /api/register-records/{id}/advance` · `send-back` · `close` · `void`; events `RegisterRecordCreated`, `RegisterRecordStageChanged`, `RegisterRecordClosed`, `RegisterRecordVoided`; SPA `register-detail.component.ts` | AUTO `RegisterEngineTests` (one stage at a time and closing is separate; two-stage register closes from its first stage; send back needs a reason and not from the first stage; void needs a reason; a move must name who made it), `RegisterHandlerTests` (edited, moved, sent back and closed with history kept), `RegisterEndpointTests` (void without a reason 400); OQ-REG-04, OQ-REG-05 | Template |
| URS-168 | A **closed** record shall be final: it cannot be edited, moved or voided (REG-031), and the database itself shall reject any update or deletion of a closed record's row. A correction is a new record. A record shall stay on the **definition version it was captured under**, so it always reads back with the fields and stage names it was written with (REG-037). | `RegisterRecord.RequireOpen` / `RequireOwnDefinition`; `RegisterRecord.DefinitionId` (FK `fk_register_record_register_definition_definition_id`, restrict); trigger `frozen_immutability` on `qams.register_record` (`qams.reject_frozen_mutation('status', 'Closed')`); `ck_register_record_status_domain`; `GetRegisterRecordByIdQuery` returns the record with its own definition | AUTO `RegisterEngineTests` (closed record cannot be edited, moved or voided; record handled only with its own definition version), `RegisterHandlerTests` (record keeps version 1 after version 2 ships; new records use version 2), `RegisterRecordIntegrityTests` on real PostgreSQL (bad status → 23514; UPDATE and DELETE of a closed row → 23514), `RegisterEndpointTests` (edit after closure 409 REG-031); OQ-REG-06 | Template |
| URS-169 | Access to registers shall be governed by one permission module, `registers`: **view**, **create**, **edit** (edit, move on, send back), **approve** (close), **void** and export. Seeded roles: Tenant Administrator and Quality Manager all actions; Department Head view / create / edit / export; Analyst view / create / edit; External Auditor view / export only. Every endpoint and every command shall be gated. One client's records shall be invisible to another client (row-level security on both record tables). | `PermissionCatalog.Registers` (`FullRecordLifecycle`); `SystemRoleCatalog` grants; `[RequirePermission]` on `RegistersController` / `RegisterRecordsController`; `[RequirePermissionPolicy]` on the six commands; FORCE RLS + `tenant_isolation` on `qams.register_record` and `qams.register_stage_change` | AUTO `CommandPolicyTests`, `ApiSurfaceSnapshotTests` (+20 lines reviewed), `RegisterEndpointTests` (unauthenticated 401; analyst creates but cannot close or void; auditor reads and every write is 403 `AUTHZ-*`; a second client sees none of the first client's records and gets 404 on its record), `RegisterHandlerTests` (another client sees none of this client's records), `RegisterRecordIntegrityTests` (both tables force RLS); OQ-REG-07 | Template |
| URS-170 | Registers shall be reachable from the menu: an **All Registers** overview with open and total counts, and one page per register, each offered only to users with `registers.view`. Every register page shall carry the register's own name in all three languages. In the GAHAR, WHO and ISO menu views each register shall be placed in the module it belongs to, and left out of a view whose framework does not require it. The register page shall draw its form from the register's definition; the record page shall show the stages, the values under the register's own field names, the permitted actions, and the stage history; a help topic shall describe the workflow. | `PageCatalog` (group `registers`; pages `registers` and `reg-<code>` × 12); `SystemMenuViewCatalog` placements and `GaharLeavesOut` / `WhoLeavesOut`; SPA `core/page-catalogue.ts`, routes `registers`, `registers/:code`, `registers/:code/:id`; `registers-overview.component.ts`, `register-list.component.ts`, `register-detail.component.ts`, `shared/ui/register-fields.component.ts`, `registers.facade.ts`; help topic `/registers`; 48 i18n entries | AUTO `RegisterPageParityTests` (a page per register in register order; page named as its register in EN/AR/FR; each view offers exactly the registers tagged for it), `PageCatalogueParityTests`, `MenuViewLabelParityTests`; Karma `registers.facade.spec.ts` (6), `navigation.service.spec.ts`; OQ-REG-08 | Template |

**Authorization — tenant upgrade gap (must be actioned before production).** `registers` is a
**new** permission module. Role seeding is additive per role name, so roles already seeded for an
**existing** client do **not** gain the `registers.*` keys: on first use no user of an existing
client — its administrator included — is offered the Registers pages or can call the API. Either an
administrator grants the keys in Roles after deployment, or a deliberate data migration is written.
Engineering has written neither. New clients provisioned after deployment get the grants.

**Records and Part 11.** Closing a register record is an **approval gated by a permission, not an
electronic signature**: no password / PIN ceremony is performed and no signature manifest is
written. Accountability is by the identified user on each stage change, the stage history, the
mandatory reasons on send-back and void, the database freeze of a closed record, and the
`RegisterRecord*` events in the hash-chained audit trail. Whether any of the twelve registers must
be a signed record is a quality decision (open point O-5). There is no segregation-of-duties rule:
the person who created a record may close it if they hold `registers.approve`.

### Open points carried by this delta (not closed by engineering)

| # | Point | Owner |
| - | ----- | ----- |
| O-1 | The field list of each register and every Arabic and French label were drafted by engineering. They have not been reviewed by a quality professional or a native-language reviewer. | Quality / product owner |
| O-2 | Where each register sits in the GAHAR, WHO and ISO views, and which registers each view leaves out (GAHAR: biosafety, service agreements, opportunities; WHO: continuity plans, opportunities), is engineering's reading of each framework. | Quality / product owner |
| O-3 | The tenant upgrade gap above: existing clients' roles need the `registers.*` grants. | Engineering + operations, before production |
| O-4 | One permission module governs all twelve registers: a user who may view one may view all. For that reason Performance Appraisal, Staffing Plan and Budget Oversight were **not** shipped; they need their own permission first. | Product owner |
| O-5 | No electronic signature on closing and no segregation of duties (see "Records and Part 11"). | QA — decide per register |
| O-6 | Not built: evidence file attachments on a record, a link from a record to a CAPA, export of a register. The `registers.export` key exists and is reserved. | Engineering backlog |
| O-7 | A **voided** record is protected by the aggregate only; the database freeze covers `Closed`. | Engineering — decide whether to extend the trigger |
| O-8 | An open record stays on its definition version when a newer version ships; there is no migration of open records to the new version. | Accepted design — QA to confirm |
| O-9 | A defect was found in the engineering browser run and fixed before commit `8fcf2a8`: the New Record form drew its fields before their controls existed, which broke the register page. No automated test covers it — by project convention feature pages have no component tests. | QA — OQ-REG-02 exercises it |
| O-10 | Dates among a record's values are shown as stored (`2027-06-30`), not in the reader's locale format; the status pill on a record ("Closed") is not translated in Arabic. | Engineering backlog |
| O-11 | The `RegisterRecordVoided` audit-trail entry was not observed in a live run; created, stage-changed and closed entries were (doc 28 §3). | QA — OQ-REG-05 |

---

## Part B — Installation Qualification (IQ) delta

| IQ | Check | Expected |
| -- | ----- | -------- |
| IQ-37 | After applying `20261205213532_AddRegisterEngine`, confirm from the catalogue: tables `saas.register_definition`, `qams.register_record`, `qams.register_stage_change`; `relrowsecurity` and `relforcerowsecurity` true and a `tenant_isolation` policy on the two `qams` tables; constraints `ck_register_record_status_domain`, `fk_register_record_register_definition_definition_id`, `fk_register_stage_change_record`; unique indexes `ux_register_definition_code_version`, `ux_register_record_tenant_id_record_ref`; trigger `frozen_immutability` enabled on `qams.register_record`. Re-run the RLS-parity and identifier-length queries (`ntqms-database` §6). After first start-up, `select count(*), max(version) from saas.register_definition` returns 12 and 1. Confirm the `registers.*` grants on existing clients' roles per the upgrade-gap note. | All present; RLS violations 0; identifiers > 62 chars 0; frozen-immutability triggers one more than before, all enabled; 12 definitions at version 1. Engineering observation in doc 28 §2. |

## Part C — Operational Qualification (OQ) delta

Evidence-engine suites: `RegisterEngineTests` (domain); `RegisterHandlerTests` (application);
`RegisterPageParityTests`, `PageCatalogueParityTests`, `MenuViewLabelParityTests`,
`CommandPolicyTests`, `ModuleBoundaryTests` (architecture); `RegisterRecordIntegrityTests` (real
PostgreSQL); `RegisterEndpointTests`, `ContractCoverageTests`, `ApiSurfaceSnapshotTests`
(functional, real pipeline); Karma `registers.facade.spec.ts`.

| OQ | Case (witnessed) | Acceptance |
| -- | ---------------- | ---------- |
| OQ-REG-01 | Sign in as a client administrator who holds the `registers` permissions; open All Registers; switch to Arabic and French. | Twelve registers listed with prefix and open / total counts; names in the chosen language; no raw key text. |
| OQ-REG-02 | Open Reagent Lot Acceptance; press New Record; leave a required field empty; then complete the form and create. | The page shows the register's name and the empty-register note; Create is disabled until every required field is filled; the record is created with number `RLA-<year>-0001` and opens in its workspace; the list and the counts show it. |
| OQ-REG-03 | By API, create a record with a required field missing, with a malformed date, and in a register that does not exist. | 422 `REG-021` naming the field; 422 `REG-023`; 404. No record is created and the next good record takes the next number with no gap. |
| OQ-REG-04 | In a three-stage register (External Documents): create a record, try to close it from Draft (API), move it to Under review, send it back without a comment, send it back with one, move it on again, approve and close. | Close from the first stage refused (409 `REG-036`); send back without a comment refused; the stage track and the history show Draft → Under review → Draft → Under review → Approved with user, time and comment. |
| OQ-REG-05 | Void an open record without a reason, then with one. Inspect the audit trail (DBA-witnessed). | Refused without a reason; with one the record is Voided, shows the reason and offers no further action; the audit trail holds `RegisterRecordCreated`, `RegisterRecordStageChanged`, `RegisterRecordClosed` and `RegisterRecordVoided` entries in an unbroken chain. |
| OQ-REG-06 | On a closed record: try Edit in the UI and `PUT` by API; DBA attempts `UPDATE` and `DELETE` of the row. | No action buttons and the "closed" note in the UI; API 409 `REG-031`; both database statements rejected with `check_violation` (23514). |
| OQ-REG-07 | As an Analyst: create a record, try to close and void it. As an External Auditor: read, then try to create and edit. As a user of a second client: list the register and open the first client's record by id. | Analyst creates; close shows "needs the approve privilege" and the API returns 403; auditor reads and every write is 403; the second client sees no records and gets 404. |
| OQ-REG-08 | With a client on each of NT Standard, GAHAR, WHO and ISO: open the sidebar. Open the help on a register page and the User Manual. | NT Standard shows the Registers module with thirteen pages; each framework view shows each register in the module recorded in doc 28 §4 and omits the registers it leaves out; the help topic and the manual entry describe the register workflow. |

## Part D — Performance Qualification (PQ) delta

None — no load dimension beyond a paged list (page size clamped to 200) over an indexed
`(tenant_id, register_code, status)`.

## Part E — Validation Summary Report (VSR) addendum

NT.QAMS gains a register engine: twelve small quality registers defined as versioned, trilingual
descriptions, with records validated against their definition, moved through stages with a kept
history, and frozen by the database once closed. Access is governed by one new permission module
with tenant isolation enforced by row-level security. The registers are placed in the NT Standard,
GAHAR, WHO and ISO menus. Engineering verification is green except one pre-existing
environment-dependent functional test (doc 28 §6, D-1). Closing a record is a permission-gated
approval without an electronic signature (O-5). Existing clients need the new permission granted
before first use (O-3). QA execution of IQ-37 and OQ-REG-01…08 on a qualified environment remains
open, as do the open points O-1…O-11; DOC-001 and SEC-001 are unaffected.

## Part F — Execution checklist for QA

- [ ] IQ-37 executed on the qualified environment, including the `registers.*` grants for existing clients (O-3).
- [ ] OQ-REG-01…08 executed and witnessed; screenshots attached, including Arabic (RTL).
- [ ] O-1 and O-2 reviewed: field lists, Arabic and French labels, and framework placements confirmed or corrected.
- [ ] O-5 decided: which registers, if any, must be signed records.
- [ ] FRA rows "Registers" (doc 02) reviewed.
- [ ] Doc 28 reviewed and signed.
