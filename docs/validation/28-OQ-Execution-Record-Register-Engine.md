# OQ Execution Record — Register Engine and the First Twelve Registers

| Field | Value |
| ----- | ----- |
| Document ID | OQR-NTQMS-028 (rev 2 — 2026-12-06; rev 1 adds §7 for URS-171…175; rev 2 adds §8 for URS-176…177) |
| Protocol | REVAL-NTQMS-005 (doc 27), Parts B and C |
| Build | branch `feature/menu-views`, commits `c05968a` and `8fcf2a8` (= `origin/dev`). The suite run in §1 was executed on the working tree that became `8fcf2a8`, immediately before it was committed; nothing changed in between. The live API run in §3 was executed on the tree that became `c05968a`. |
| Environment | Engineering workstation (Windows Server 2022). **Throwaway** PostgreSQL 17.2 at `127.0.0.1:55432` (data directory `E:\pg-verify`), non-superuser owner, full migration chain applied from empty to fresh databases for each run. API run from source on `127.0.0.1:5099`; SPA dev server on `localhost:4311` proxied to that API; Chromium-based browser pane at 1024 × 768. The production database and instance and the test instance (`:5080`) on the same host were **not touched**. Every throwaway database was dropped and the servers stopped after the runs. |
| Status | **Engineering dry run — NOT a qualified execution.** Unsigned. QA re-executes on a qualified environment. |

**Signature block:**

| Activity | Name | Signature | Date |
| -------- | ---- | --------- | ---- |
| Executed by (Engineering dry run) | | | |
| Reviewed by (QA) | | | |

## 1. Automated evidence engines

| Suite | Result (observed) |
| ----- | ----------------- |
| Domain unit (`NT.QAMS.Domain.UnitTests`) | 575 passed, 0 failed (+22 over doc 26: `RegisterEngineTests`) |
| Application unit | 191 passed, 0 failed (+10: `RegisterHandlerTests`) |
| Architecture | 218 passed, 0 failed (+8, incl. `RegisterPageParityTests` 3; `Registers` added to the module-boundary list) |
| Integration (real PostgreSQL, throwaway) | 35 passed, 9 skipped (environment-conditional), 0 failed (+2: `RegisterRecordIntegrityTests`) |
| WebApi functional | 115 passed, **1 failed** — `StartupSeedingResilienceTests.An_unreachable_database_defers_the_seeding_instead_of_throwing` (D-1). +5 `RegisterEndpointTests`; the register record list added to `ContractCoverageTests`. `ApiSurfaceSnapshotTests` passes; the approved snapshot gained 20 lines (10 routes × versioned alias), reviewed line by line before approval. |
| Frontend unit (Karma, ChromeHeadless) | 174 of 174 SUCCESS (+6: `registers.facade.spec.ts`) |
| Frontend production build | Clean (one pre-existing NG8113 warning in `sigma-detail.component.ts`, unrelated) |

Two existing tests had their expectations updated because the catalogue grew, not because behaviour
regressed: `MenuCustomizationTests.Without_a_customization_the_resolved_menu_is_the_view` (the WHO
view now also leaves out two registers) and
`NavigationHandlerTests.The_view_list_shows_every_page_…` (it now checks the NT Standard view,
since the GAHAR view no longer places every page). One Karma expectation was updated for the same
reason (the fallback menu drops the Registers module for a user without `registers.view`).

## 2. IQ-37 — catalogue observations (throwaway PG)

- Full migration chain applied from an empty database.
- Tables: `saas.register_definition`, `qams.register_record`, `qams.register_stage_change`.
- Row-level security: `register_record` enabled and forced; `register_stage_change` enabled and
  forced; policies `register_record.tenant_isolation`, `register_stage_change.tenant_isolation`.
- Constraints: `ck_register_record_status_domain`, `fk_register_record_register_definition_definition_id`,
  `fk_register_stage_change_record`, `pk_register_definition`, `pk_register_record`, `pk_register_stage_change`.
- Indexes: `ix_register_record_definition_id`, `ix_register_record_tenant_id_register_code_status`,
  `ix_register_stage_change_tenant_id_register_record_id`, `ux_register_definition_code_version`,
  `ux_register_record_tenant_id_record_ref`, and the three primary keys.
- RLS-parity query: 0 rows. Identifiers > 62 chars: 0. `frozen_immutability` triggers: 18, all enabled.
- Round-trip: down to `AddClientMenuCustomization` → no `register_*` table; re-applied → all three present.
- `deploy/migrations.sql` regenerated from the model (17 mentions of `register_record`).
- After API start-up: `saas.register_definition` holds 12 rows, all version 1.
- The `registers.*` grants for **existing** clients (doc 27, O-3) were **not** exercised: every
  client in these runs was newly provisioned.

## 3. OQ-REG observations — live API (engineering)

One newly provisioned client; generated, throwaway credentials.

| OQ | Observed |
| -- | -------- |
| OQ-REG-01 (API half) | `GET /api/registers` → 12 registers, prefixes BIO BCP EXD HAZ IFV LSV OPP PQR RLA RFL SVA WST. `GET /api/registers/external-documents` → version 1, 9 fields, stages `draft > review > approved`, Arabic name "الوثائق الخارجية". |
| OQ-REG-03 | Record with only the issuer given → 422 `REG-021`, title "'Edition / version' is required." |
| OQ-REG-04 | External Documents record created (`EXD-2026-0001`, due 2027-12-01). Close from the first stage → 409 `REG-036`. Advance → 204. Send back with an empty comment → 400. Close → 204. Detail: Closed, stage `approved`, history `draft>review, review>approved`, created by Admin. List filtered `status=Closed` → 1 record, stage label "Approved". The send-back-with-comment path was not exercised live (automated only). |
| OQ-REG-06 | Edit after closure → 409 `REG-031`. Stored row: status Closed, `field_values` holding the five entered values. Direct `UPDATE qams.register_record SET title = …` as a superuser with the RLS bypass → rejected: "signed/approved record is immutable and cannot be modified or deleted (qams.register_record is Closed)". Direct DELETE was not attempted live; it is covered by `RegisterRecordIntegrityTests`. |
| OQ-REG-05 (partial) | Audit trail for the run: `RegisterRecordCreated`, `RegisterRecordStageChanged` ×2, `RegisterRecordClosed`. No record was voided live, so `RegisterRecordVoided` was **not observed** (O-11). |

API error log: only the expected refusals above (validation failure, the required-field refusal,
the two state-transition refusals), each logged twice by the logging behaviour and the exception
handler; no other error entries.

## 4. OQ-REG observations — browser (engineering)

One newly provisioned client on NT Standard, signed in as its administrator.

| OQ | Observed in the browser |
| -- | ----------------------- |
| OQ-REG-01 | Sidebar shows a "Registers" module between Documents & Records and Clinical Governance. All Registers lists the twelve registers with prefix and 0 / 0 counts. In Arabic the module lists "كل السجلات النوعية" and the twelve registers under their Arabic names. French was not opened. |
| OQ-REG-02 | Reagent Lot Acceptance page shows its own name, the help button and "No records in this register yet." New Record draws Title, the nine register fields (optional ones marked), Owner and Due date; the choice lists show the register's values. Create stayed disabled with one required choice unset and enabled once it was set. Create → record `RLA-2026-0001` opened in its workspace; the list row reads "RLA-2026-0001 · Glucose lot L-2291 · Open · Open"; Total count 1. |
| OQ-REG-04 (two-stage register) | Workspace shows stages Open / Completed, the values under the register's field names, and Edit, "Approve and close", "Void record". Edit opened pre-filled; a remark was added and saved and shows in the details. "Approve and close" → status Closed, stage Completed highlighted, history "Open → Completed · Admin · time", and no action buttons. A three-stage register, Send back and Void were **not exercised** in the browser. |
| Arabic (RTL) | Record workspace in Arabic: `dir=rtl`, no horizontal overflow; field names, the decision "مقبول", stage names "مفتوح" / "مكتمل" and the closed note are translated. The status pill reads "Closed" untranslated and dates among the values read `2027-06-30` (O-10). |

**Defect found and fixed during this run (doc 27, O-9).** On first load the register page showed
the generic title and no list: the New Record form was drawing the register's fields before their
form controls had been built, and the resulting errors ("Cannot find control with name: …") stopped
the page rendering. The form is now drawn only while it is open. After the fix the page loaded
correctly and the console showed no new errors; the remaining entries were from the earlier load.

**Menu placement as built** (page key → module key of each view; QA confirms against O-2):

| Register page | GAHAR | WHO | ISO |
| ------------- | ----- | --- | --- |
| `registers` (overview) | `imt` | `qse7` | `c8` |
| `reg-external-documents` | `imt` | `qse7` | `c8` |
| `reg-hazardous-materials` | `efs` | `qse12` | `c6` |
| `reg-waste-management` | `efs` | `qse12` | `c6` |
| `reg-biosafety-risk-assessments` | left out | `qse12` | `c6` |
| `reg-continuity-plans` | `efs` | left out | `c7` |
| `reg-purchase-quality-reviews` | `ogm` | `qse4` | `c6` |
| `reg-reagent-lot-acceptance` | `das` | `qse4` | `c7` |
| `reg-referral-laboratories` | `ogm` | `qse4` | `c6` |
| `reg-service-agreements` | left out | `qse11` | `c6` |
| `reg-opportunities` | left out | left out | `c8` |
| `reg-lis-validations` | `imt` | `qse6` | `c7` |
| `reg-interface-verifications` | `imt` | `qse6` | `c7` |

The framework views themselves were **not opened in a browser** with registers in them; the
placement above is evidenced by `RegisterPageParityTests` and the view definitions only.

## 5. Not executed by engineering

OQ-REG-07 (analyst, auditor and second-client cases) and OQ-REG-08 were not executed live or in a
browser. OQ-REG-07 is covered by `RegisterEndpointTests`; OQ-REG-08 by `RegisterPageParityTests`.

## 7. Rev 1 — evidence, CAPA link, confidential registers, upgrade grant, seven registers (2026-12-06)

Build: the working tree that became commit `b8730f8`, run immediately before the commit. Same
throwaway PostgreSQL 17.2; fresh databases per run; all dropped and the servers stopped afterwards.

| Suite | Result (observed) |
| ----- | ----------------- |
| Domain unit | 579 passed, 0 failed (+4) |
| Application unit | 197 passed, 0 failed (+6, incl. `RegisterGrantMigrationTests`) |
| Architecture | 222 passed, 0 failed (+4) |
| Integration (real PostgreSQL) | 36 passed, 9 skipped, 0 failed (+1). On the database that already held a provisioned client the same suite reported 38 passed, 7 skipped — two data-conditional tests ran there. |
| WebApi functional | 117 passed, **1 failed** — the same environmental `StartupSeedingResilienceTests` (D-1). +2 `RegisterEndpointTests`. `ApiSurfaceSnapshotTests` passes; the approved snapshot gained 8 lines (4 routes × versioned alias), reviewed. |
| Frontend unit (Karma) | 176 of 176 SUCCESS (+2) |
| Frontend production build | Clean (the same pre-existing NG8113 warning) |

Three earlier expectations were updated because the catalogue grew: the WHO view's left-out pages
are now read from the catalogue instead of being repeated in the test; the register list for a
user without confidential access is expected to hold the non-confidential registers; and the
administrator is expected to see 19 registers.

**IQ-38 — catalogue (throwaway PG).** RLS enabled and forced on `register_evidence`,
`register_record`, `register_stage_change`. Constraints `fk_register_evidence_record`,
`fk_register_record_linked_nonconformance`, `pk_register_evidence`. Indexes
`ix_register_record_tenant_id_linked_nc_id`, `ux_register_evidence_tenant_record_file`. RLS-parity
0 rows; identifiers > 62 chars 0; `frozen_immutability` on `register_record` still enabled. After
start-up: 19 definitions, 3 confidential. `deploy/migrations.sql` regenerated.

**IQ-38 / OQ-REG-12 — simulated upgrade of an existing client.** A client was provisioned on the
fully migrated database, so its five built-in roles carried the seeded register grants: 23 keys.
The database was then taken **down** to `AddRegisterEngine`: the grants were gone ("none") and the
evidence table removed — the state of a client created before this release. Migrating **up** again
restored the grants, and the result was compared with the seeded set as text: **identical**.
Per role: Tenant Administrator 7, Quality Manager 7, Department Head 4, Analyst 3, External
Auditor 2. A second `update` changed nothing. Not done: an upgrade of a copy of a real client
database, and the revoke-then-restart check (OQ-REG-12).

| OQ | Observed — live API on the upgraded database |
| -- | --------------------------------------------- |
| OQ-REG-11 | Administrator: 19 registers, confidential BGT PAP STP. Analyst created; analyst: 16 registers, 0 confidential; `GET /api/registers/performance-appraisals` → 403 `AUTHZ-016`. |
| OQ-REG-09 | QC Exceptions record `QCX-2026-0001` created. PDF uploaded and attached → 200; same file again → 422 `REG-043`. Removing evidence without `X-Change-Reason` → 400. After closing the record, attaching another file → 409 `REG-031`. Stored: 1 evidence row. |
| OQ-REG-10 | Nonconformance `NC-2026-0001` raised and linked → 204; unknown number → 422 `REG-048`; detail shows evidence `evidence.pdf` and nc `NC-2026-0001`. |
| Audit trail | `RegisterRecordCreated`, `RegisterEvidenceAttached`, `RegisterRecordLinkedToNc`, `RegisterRecordStageChanged` ×2, `RegisterRecordClosed`. |

API error log: only the four expected refusals above.

| OQ | Observed — browser (Arabic interface; one new client, administrator) |
| -- | ------------------------------------------------------------------- |
| OQ-REG-01 / 11 | All Registers lists 19 registers; the three confidential ones carry the "سري" tag; the sidebar offers 20 register links. |
| OQ-REG-09 | On an Out-of-Tolerance record: a PDF chosen in the file input was uploaded and listed with user and time, with Download and Remove. Remove opened the "reason for change" dialog; it was cancelled and the evidence stayed. Removal with a reason and Download were not completed in the browser. |
| OQ-REG-10 | Link disabled while the number is empty; `NC-0000-0000` → the message "No nonconformance has the number 'NC-0000-0000'."; `NC-2026-0001` → shown as linked. Unlink was not exercised in the browser. |
| OQ-REG-04 (three-stage register, closes part of D-3) | "Move to next stage" → Under review, with Edit, Send back, Approve and close, Void offered. Send back opened the reason prompt; with a reason the record returned to Draft and the history shows both moves with user, time and reason. Pressing Enter in the prompt did not submit it — the Confirm button did; that is how the shared prompt behaves. |

Console: no new script errors; the entries present were from the earlier session (doc 27 O-9).

**Not executed for rev 1:** a restricted user in the browser; French; Void; the seven new
registers' forms beyond the two used above; the framework views with the new registers in them
(evidenced by `RegisterPageParityTests` only).

## 8. Rev 2 — follow-up registers raised against their source (2026-12-06)

Build: the working tree that became commit `58ce86c`, run before the commit. Same throwaway
PostgreSQL 17.2; fresh databases per run; all dropped and the servers stopped afterwards.

| Suite | Result (observed) |
| ----- | ----------------- |
| Domain unit | 583 passed, 0 failed (+4 `RegisterSourceTests`) |
| Application unit | 206 passed, 0 failed (+9 `RegisterSourceLinkTests`) |
| Architecture | 222 passed, 0 failed (one approved read-guard entry added for `CreateRegisterRecordHandler`) |
| Integration (real PostgreSQL) | 37 passed, 8 skipped, 0 failed |
| WebApi functional | 118 passed, **1 failed** — the same environmental `StartupSeedingResilienceTests` (D-1). +1 `RegisterEndpointTests`. The approved API snapshot gained 4 lines (2 routes × versioned alias), reviewed. |
| Frontend unit (Karma) | 182 of 182 SUCCESS (+6) |
| Frontend production build | Clean (the same pre-existing NG8113 warning) |

**IQ-39 (catalogue, throwaway PG).** Migrations applied from empty; down to
`GrantRegisterPermissions` removed the three columns; up restored them. Observed: `source_id uuid`,
`source_kind varchar(30)`, `source_ref varchar(300)`, all nullable; both CHECK constraints
validated; `ix_register_record_tenant_source` on `(tenant_id, source_kind, source_id)`;
identifiers over 62 characters 0; RLS parity violations 0. An update setting `source_ref` to null
on a linked record was rejected by `ck_register_record_source_whole`; one setting `source_kind` to
`Sample` by `ck_register_record_source_kind_domain`. `deploy/migrations.sql` regenerated.

**Definition versions on upgrade (simulated).** A new database starts with 19 definitions, 4 with
a source, all version 1. To stand in for a database of the previous release, the `source` key was
removed from all 19 stored definitions and the old typed field put back on one of them; after the
next start-up exactly four version-2 rows existed (alternative-assessments PtPlan,
oot-impact-assessments Equipment, qc-exceptions QcRun, traceability-chains ReferenceStandard), 23
rows in all for 19 registers; a second start-up added none.

**OQ-REG-13 / 14 — live API.**

| Step | Observed |
| ---- | -------- |
| Picker options, one source of each kind in the client | `EQP-2026-0001 — Analytical balance`; `Glucose · Analyser 2 · 2026-12-06 06:48 UTC · 1-3s,R-4s` (the in-control run of the same profile not offered); `PTP-2026-0001 (2026)`; `RS-2026-0001 — Glucose CRM` |
| Create without a source / against a reference standard's id / with the old typed field | 422 `REG-049` / 422 `REG-051` / 422 `REG-020` |
| Four valid records | `OOT-2026-0001` [Equipment], `QCX-2026-0001` [QcRun], `ALT-2026-0001` [PtPlan], `MTC-2026-0001` [ReferenceStandard], each reading back with its source label; the OOT number is 0001 after three refused attempts |
| By-source lists | instrument → OOT-2026-0001 (Draft, Open); QC profile → QCX-2026-0001; PT plan → ALT-2026-0001; standard → MTC-2026-0001 |
| Unknown kind / a profile given for equipment | 422 `REG-052` / 422 `REG-053` |
| Edit sending another `sourceId` | 204; title changed, source unchanged |

Server log: only the expected refusals.

**OQ-REG-13 / 14 — browser (English, one check in Arabic).** Instrument page: the card
"Out-of-Tolerance Impact Assessments" with "No records raised yet." and "Raise record". Raise
record opened the New Record form with "EQP-2026-0001 — Analytical balance" chosen and no typed
equipment field. After Create the record page showed "Equipment EQP-2026-0001 — Analytical balance"
linking to the instrument; back on the instrument the card listed OOT-2026-0001, Draft, Open,
linking to the record. QC profile page: "Raise exception" on the run with 1-3s,R-4s and none on
the in-control run; it opened the QC Exceptions form with that run chosen. In Arabic the same form
drew right-to-left with the labels "تشغيل ضبط الجودة" and "ابحث بالرقم أو الاسم". No new console errors.

**Not executed for rev 2:** in the browser — the PT plan and reference standard pages, the QC
profile card with a record in it, the picker search, a user without `registers.view` or without
`registers.create` (Karma only), French; a retired instrument over HTTP (handler test only); an
upgrade of a real pre-release database.

## 6. Deviations

| # | Deviation | Disposition |
| - | --------- | ----------- |
| D-1 | `StartupSeedingResilienceTests` fails on this host (port 5433 occupied by another PostgreSQL). | Environmental, pre-existing, unrelated to this change (same as doc 24 D-1 and doc 26 D-1). Re-run on a host where 5433 is free. |
| D-2 | The suites were run on the working tree before it was committed, not re-run from a clean checkout of `8fcf2a8`. | Informational — the committed tree is the tree that was tested. |
| D-3 | Browser coverage is partial: no three-stage register, Send back, Void, search or filter, French, restricted user, or framework view was exercised in the browser. | Open — QA executes OQ-REG-01…08. Not to be reported as verified. |
| D-4 | `RegisterRecordVoided` not observed in the audit trail. | Open — QA confirms in OQ-REG-05. |
| D-5 | The `registers.*` grants for existing clients were not exercised. | Rev 1: exercised as a simulated upgrade (§7); still open for a real upgraded database — IQ-38 / OQ-REG-12. |
| D-6 *(rev 1)* | The rev 1 suites were run on the working tree before commit `b8730f8`, not from a clean checkout. | Informational — the committed tree is the tree that was tested. |
| D-7 *(rev 2)* | The rev 2 suites and dry runs were made on the working tree before commit `58ce86c`, not from a clean checkout. | Informational — the committed tree is the tree that was tested, except one help-text line added after the frontend build and Karma run (type-checked only). |
| D-8 *(rev 2)* | Browser coverage of rev 2 is partial (see "Not executed for rev 2"). | Open — QA executes OQ-REG-13…14 on all four source pages. |
