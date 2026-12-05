# OQ Execution Record — Register Engine and the First Twelve Registers

| Field | Value |
| ----- | ----- |
| Document ID | OQR-NTQMS-028 (rev 0 — 2026-12-06) |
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

## 6. Deviations

| # | Deviation | Disposition |
| - | --------- | ----------- |
| D-1 | `StartupSeedingResilienceTests` fails on this host (port 5433 occupied by another PostgreSQL). | Environmental, pre-existing, unrelated to this change (same as doc 24 D-1 and doc 26 D-1). Re-run on a host where 5433 is free. |
| D-2 | The suites were run on the working tree before it was committed, not re-run from a clean checkout of `8fcf2a8`. | Informational — the committed tree is the tree that was tested. |
| D-3 | Browser coverage is partial: no three-stage register, Send back, Void, search or filter, French, restricted user, or framework view was exercised in the browser. | Open — QA executes OQ-REG-01…08. Not to be reported as verified. |
| D-4 | `RegisterRecordVoided` not observed in the audit trail. | Open — QA confirms in OQ-REG-05. |
| D-5 | The `registers.*` grants for existing clients were not exercised. | Open — IQ-37 / O-3. |
