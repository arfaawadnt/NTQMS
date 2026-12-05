# OQ Execution Record — Menu Views per Client and Client Naming

| Field | Value |
| ----- | ----- |
| Document ID | OQR-NTQMS-026 (rev 0 — 2026-12-05) |
| Protocol | REVAL-NTQMS-004 (doc 25), Parts B and C |
| Build | branch `feature/menu-views` at `79ce523` (= `origin/dev`), clean working tree for the suite run in §1; `MenuViewEndpointTests` was added afterwards and is in the same commit as this record |
| Environment | Engineering workstation (Windows Server 2022). **Throwaway** PostgreSQL 17.2 at `127.0.0.1:55432` (data directory `E:\pg-verify`), non-superuser owner, full migration chain applied from empty to three fresh databases (suites; live run A; live run B). API run from source on `127.0.0.1:5099`. The production database and instance and the test instance (`:5080`) on the same host were **not touched**. All three databases were dropped and the server stopped after the run. |
| Status | **Engineering dry run — NOT a qualified execution.** Unsigned. QA re-executes on a qualified environment. |

**Signature block:**

| Activity | Name | Signature | Date |
| -------- | ---- | --------- | ---- |
| Executed by (Engineering dry run) | | | |
| Reviewed by (QA) | | | |

## 1. Automated evidence engines

| Suite | Result (observed) |
| ----- | ----------------- |
| Domain unit (`NT.QAMS.Domain.UnitTests`) | 553 passed, 0 failed |
| Application unit | 181 passed, 0 failed |
| Architecture | 210 passed, 0 failed — incl. `PageCatalogueParityTests`, `MenuViewLabelParityTests`, `CommandPolicyTests`, `CommandHandlerScopeTests` |
| Integration (real PostgreSQL, throwaway) | 33 passed, 9 skipped (environment-conditional), 0 failed |
| WebApi functional | First run at `79ce523`: 106 passed, **1 failed**. Second run with `MenuViewEndpointTests` (+4) added: 110 passed, **1 failed**. The failure both times is `StartupSeedingResilienceTests.An_unreachable_database_defers_the_seeding_instead_of_throwing` (D-1). `ApiSurfaceSnapshotTests` passes; the approved snapshot gained 12 lines over the three commits (6 routes × versioned alias), reviewed. |
| Frontend unit (Karma, ChromeHeadless) | 168 of 168 SUCCESS |
| Frontend production build | Clean (one pre-existing NG8113 warning in `sigma-detail.component.ts`, unrelated) |

Solution build: 0 errors, 6 warnings.

## 2. IQ-36 — catalogue observations (throwaway PG)

- Full migration chain applied from an empty database.
- Tables: `saas.menu_view`, `saas.tenant_navigation`.
- Indexes: `pk_menu_view`, `ux_menu_view_code` (unique), `pk_tenant_navigation`,
  `ux_tenant_navigation_tenant_id` (unique), `ix_tenant_navigation_menu_view_id`.
- Foreign keys on `tenant_navigation`: `fk_tenant_navigation_menu_view_menu_view_id → saas.menu_view`,
  `fk_tenant_navigation_tenant_tenant_id → saas.tenant`.
- Columns of `tenant_navigation`: `id`, `tenant_id`, `menu_view_id` (uuid, not null); audit stamps;
  `base_view_version` (integer, nullable); `change_reason` (varchar, nullable); `overrides` (jsonb,
  nullable); `revision` (integer, not null).
- RLS-parity query: 0 rows. Identifiers > 62 chars: 0.
- Round-trip: down to `AddTenantNavigation` → `overrides` column count 0; down to `AddMenuView` →
  `tenant_navigation` table count 0; re-applied → `overrides` column count 1.
- `deploy/migrations.sql` is byte-identical (line endings aside) to a freshly generated idempotent script.
- After API start-up: `saas.menu_view` holds `gahar` v1 (11 modules), `iso` v1 (7), `nt-standard` v1 (9), `who` v1 (14).

## 3. OQ-MNV observations (live API, engineering)

All cases below were driven through the HTTP API with generated, throwaway credentials. **No case
was executed in a browser** (D-2); the UI halves of OQ-MNV-02, 04, 05, 06 and 08 are covered by
Karma only in this dry run.

| OQ | Observed |
| -- | -------- |
| OQ-MNV-02 (API half) | `GET /api/platform/menu-views` as platform administrator: `nt-standard` 9 modules / 63 pages, `gahar` 11 / 63, `iso` 7 / 57, `who` 14 / 58, each 0 clients before provisioning. |
| OQ-MNV-03 | Provision on WHO → 201; provision on an unknown view (`jci`) → 422 and no client created (1 tenant listed). Tenant administrator's menu: view `who` v1, 14 modules (`overview qse1 … qse12 admin`), 58 pages, Nonconformances labelled by `menu.who.page.nonconformances`, Incidents not offered. Tenant administrator → `GET /api/platform/menu-views` 403; → `PUT /api/tenants/{id}/menu-view` 403. Platform assigns GAHAR → 204; menu: `gahar` v1, 11 modules (`overview apc pcc das efs ipc ogm wfm imt qpi admin`), 63 pages, Incidents offered. Platform assigns ISO → 204; menu: `iso` v1, 7 modules (`overview c4 c5 c6 c7 c8 admin`), 57 pages, Incidents not offered. Platform assigns an unknown view → 422. One `tenant_navigation` row; three `ClientMenuViewAssigned` outbox events. |
| OQ-MNV-04 (API half) | Two clients A and B provisioned on NT Standard. Designer for A opens at revision 0, not customised, 9 modules, 0 hidden. Tenant administrator of A → designer read 403, save 403. Platform save (new module `custom-1` "Failure Analysis" / "تحليل الإخفاق" in second position holding FMEA renamed "FMEA Register"; Mortality Review hidden; reason "Requested by the client quality manager.") → 204. A's user menu: modules `overview custom-1[Failure Analysis] improvement docs clinical risk resources people analytical admin`; FMEA in `custom-1` with the client label; Mortality Review not offered; 62 pages. B's user menu: standard modules, FMEA in `risk` with no client label, Mortality Review offered, 63 pages. Designer reopened: customised, revision 1, hidden `mortality-review`, reason as entered. Tenant list flags: A customised, B not. |
| OQ-MNV-05 (API half) | Save hiding `users` at the current revision → 422, `code` `MNV-033`, title "These pages cannot be left out of a client's menu: users. Without them the client could not administer its own users." |
| OQ-MNV-06 (API half) | The first save repeated with its original revision 0 → 422, title "This client's menu was changed by someone else since it was opened. Reload it and apply the change again." A's menu unchanged. (See O-3 in doc 25: 422, not 409.) |
| OQ-MNV-07 | Reset with an empty reason → 400. Reset with a reason at revision 1 → 204; A's user menu: standard modules, FMEA back in `risk`, no client label, Mortality Review offered, 63 pages. `tenant_navigation` for the run: 1 row, revision 2, `overrides` null. Outbox: `ClientMenuCustomized` 1, `ClientMenuReset` 1, `ClientMenuViewAssigned` 1. Audit trail (`audit.audit_trail`, read with the RLS bypass as a superuser): `ClientMenuViewAssigned` at sequence 3 and `ClientMenuCustomized` at sequence 4 with payload `revision 1` and the reason text, each entry's `prev_hash` equal to the previous entry's `entry_hash`. The API was stopped before the outbox processor reached the `ClientMenuReset` event (2 of 3 processed), so that entry was **not observed** in the audit trail. |
| OQ-MNV-01, OQ-MNV-08 | Not executed live. Covered by the automated suites only (`NavigationHandlerTests`; Karma `navigation.service`, `page-header.component`, `manual.component` specs). |

API error log during the live runs: only the expected refusals above (each domain refusal and
validation failure is logged at error level by `LoggingBehavior` and the exception handler); no
other error entries.

## 4. `MenuViewEndpointTests` (added with this record)

Four real-pipeline cases, all passing: the menu needs a signed-in user (401); a tenant user is
refused on the view list, assignment, designer read, save and reset (403) and the menu is left as
it was; a client follows the view it is provisioned on and the view it is moved to, and an unknown
view is refused `MNV-021`; a saved arrangement changes one client's menu and not another's, a stale
revision is refused `MNV-409`, hiding Users is refused `MNV-033`, a reset without a reason is
refused 400, and a reset restores the page.

## 5. Deviations

| # | Deviation | Disposition |
| - | --------- | ----------- |
| D-1 | `StartupSeedingResilienceTests` fails on this host (port 5433 occupied by another PostgreSQL). | Environmental, pre-existing, unrelated to this change (same as doc 24 D-1). Re-run on a host where 5433 is free. |
| D-2 | No browser execution: the Menu Views page, the Tenants view selector, the menu designer (including Arabic / RTL) and the renamed headings, help, manual and privilege matrix were not opened in a browser. | Open — QA executes OQ-MNV-01…08 in the UI. Not to be reported as verified. |
| D-3 | The `ClientMenuReset` audit-trail entry was not observed (API stopped before the outbox processor ran). The event was in the outbox, and the two earlier events were observed in the chain. | Open — QA confirms in OQ-MNV-07. |
| D-4 | The Karma run and the production build were executed at the same tree as `79ce523` before it was committed, not re-run after the commit. No frontend file changed in between. | Informational. |
