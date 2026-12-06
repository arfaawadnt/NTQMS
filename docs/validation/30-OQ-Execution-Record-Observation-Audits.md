# OQ Execution Record — Observation Audits

| Field | Value |
| ----- | ----- |
| Document ID | OQR-NTQMS-030 (2026-12-06) |
| Protocol | REVAL-NTQMS-006 (doc 29), Parts B and C |
| Build | branch `feature/menu-views`, commit `bf6111a`. The runs below were executed on the working tree that became `bf6111a`, immediately before it was committed; nothing changed in between. |
| Environment | Engineering workstation (Windows Server 2022). **Throwaway** PostgreSQL 17.2 at `127.0.0.1:55432` (data directory `E:\pg-verify`), non-superuser owner, full migration chain applied from empty to a fresh database. The production database and instance and the test instance (`:5080`) on the same host were **not touched**. |
| Status | **Engineering dry run — NOT a qualified execution.** Unsigned. QA re-executes on a qualified environment. **Automated suites only: no screen was opened in a browser and no live API session was run for this delta (D-2).** |

**Signature block:**

| Activity | Name | Signature | Date |
| -------- | ---- | --------- | ---- |
| Executed by (Engineering dry run) | | | |
| Reviewed by (QA) | | | |

## 1. Automated evidence engines

| Suite | Result (observed) |
| ----- | ----------------- |
| Domain unit (`NT.QAMS.Domain.UnitTests`) | 594 passed, 0 failed (+11 over doc 28 rev 2: `ObservationAuditTests`) |
| Application unit | 215 passed, 0 failed (+9: `ObservationAuditHandlerTests`) |
| Architecture | 223 passed, 0 failed (+1: `ObservationAudits` added to the module-boundary list; `RecordMeasurementFromObservationsHandler` recorded as an approved read of another module) |
| Integration (real PostgreSQL, throwaway) | 38 passed, 9 skipped, 0 failed (+2: `ObservationAuditIntegrityTests`, both passed). All nine skips are data-conditional tests that need rows the freshly migrated database does not hold (for example "no nonconformance rows to hang a child from"); one more than in doc 28 rev 2 because that run's database held a provisioned client and this one did not. |
| WebApi functional | 123 passed, **1 failed** — `StartupSeedingResilienceTests.An_unreachable_database_defers_the_seeding_instead_of_throwing` (D-1). +5 `ObservationAuditEndpointTests`. `ApiSurfaceSnapshotTests` passes; the approved snapshot gained 14 lines (7 routes × versioned alias), reviewed line by line before approval. |
| Frontend unit (Karma, ChromeHeadless) | 187 of 187 SUCCESS (+5: `observation-audits.facade.spec.ts`) |
| Frontend production build | Clean (one pre-existing NG8113 warning in `sigma-detail.component.ts`, unrelated) |
| Solution build | 0 errors |

A first run of the application suite failed one existing rule,
`RelationalNameTruncationTests.No_free_text_column_is_a_bounded_varchar_of_1000_or_more`: the
note and the void reason had been mapped as bounded columns. They were changed to unbounded `text`
(length held by the validators) before the run recorded here.

## 2. IQ-40 — catalogue observations (throwaway PG)

Migrations applied from an empty database, taken down to `AddRegisterSourceLink` (observation
tables: 0) and up again without error.

| Check | Observed |
| ----- | -------- |
| Tables and RLS | `observation_audit rls=true force=true`, `observation_line rls=true force=true` |
| Constraints | `ck_observation_audit_counts`, `ck_observation_audit_status_domain`, `ck_observation_line_counts`, `fk_observation_line_audit`, `pk_observation_audit`, `pk_observation_line` — all validated |
| Indexes | `ix_observation_audit_tenant_id_tool_code_observed_on`, `ux_observation_audit_tenant_id_audit_ref`, `ux_observation_line_tenant_audit_criterion` (+ the two primary keys) |
| Identifiers over 62 characters | 0 |
| RLS-parity violations (tenant tables without forced RLS and a `tenant_isolation` policy) | 0 |
| Idempotent deploy script | `deploy/migrations.sql` regenerated; contains both new migrations |
| Upgrade grant on a database with existing clients | **Not observed** — the database had no client when the grant migration ran. The SQL is pinned to the seeded roles by `ObservationAuditHandlerTests.The_upgrade_grant_matches_…` only (D-3). |

## 3. OQ-OBS observations — by automated test only

| OQ | What the automated suites observed | Not observed |
| -- | ---------------------------------- | ------------ |
| OQ-OBS-01 | The API returns the five tools in order. | Sidebar placement, names in three languages, right-to-left layout. |
| OQ-OBS-02 | An audit of 12 / 9 and 9 / 8 reads back 21 / 17 = 81.0 % with the criteria in the tool's order, the observer's name and an `OBS-` number. | The entry form and its disabled-save behaviour. |
| OQ-OBS-03 | `OBS-004` (422), `OBS-002`, `OBS-003`, unknown tool (404); the database rejected a bad status, compliant above opportunities, zero opportunities, a negative line count and a line above its opportunities (23514), and a duplicate number (23505). | — |
| OQ-OBS-04 | Void without a reason 400; with a reason 204; second void 409 `OBS-011`. There is no update endpoint in the API snapshot. | The void control on screen. |
| OQ-OBS-05 | By unit and month: ICU 30 / 24 = 80.0 %, ICU 8 / 8 = 100.0 %, Ward 3 40 / 22 = 55.0 %; overall 78 / 54 = 69.2 %; criterion 70 / 46 = 65.7 %; a criterion never observed has no percentage; a voided audit, another tool's audit and an audit older than twelve months changed nothing. | The tables on screen. |
| OQ-OBS-06 | Monthly indicator: 42 / 50 = 84 for the month, note "From 2 observation audit(s), tool 'hand-hygiene', all units."; one unit only gives 75; second send `IND-016`; no audits `IND-021`; without the view permission `AUTHZ-017` and no measurement written. | The Send to indicator form; the measurement on the indicator's page. |
| OQ-OBS-07 | Analyst records and is refused void (403); External Auditor reads and is refused recording (403); anonymous 401. | A second client's view (isolation rests on the RLS check in §2 and the shared tenant filter); the WHO and ISO sidebars; an upgraded client's Analyst. |

## 4. Not executed by engineering

- Any screen in a browser, in any language (D-2).
- A live API session outside the test host.
- The upgrade grant against a database holding clients (D-3).
- Cross-client read of an audit by id.

## 5. Deviations

| # | Deviation | Disposition |
| - | --------- | ----------- |
| D-1 | `StartupSeedingResilienceTests.An_unreachable_database_defers_the_seeding_instead_of_throwing` fails on this workstation because another PostgreSQL answers on `127.0.0.1:5433`, the port the test expects to be closed. Same failure as docs 26 and 28; unrelated to this delta. | Environmental — expected to pass on a host without that listener |
| D-2 | **The screens were not opened in a browser.** The page compiles in the production build and its facade is unit-tested, but layout, the entry form, translations in place and right-to-left rendering are unobserved. The previous delta's browser run found a real defect that no automated test caught (doc 27 O-9). | **Open** — engineering browser run before QA executes OQ-OBS-01, 02, 04 |
| D-3 | The upgrade grant ran against a database with no clients, so no row was granted. | Open — IQ-40 on a database upgraded from a pre-release copy |
