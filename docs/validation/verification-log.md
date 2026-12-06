# Verification Log — full-suite execution record

| Field | Value |
| ----- | ----- |
| Document ID | VLOG-NTQMS-001 |
| Purpose | A durable, dated record of every full test-suite execution: what ran, against what, and what it produced |
| Owner | Engineering appends; QA reads |
| Started | 2026-08-01 |

## Why this exists

Test runs were previously evidenced only by a green tick in CI and by prose in commit messages.
CI logs age out, and prose is not a record. For a system under 21 CFR Part 11 the *fact that
verification was performed* is itself evidence, so it belongs in the repository alongside the
thing it verifies.

**What this log is not.** It is not qualification. Every run below was executed on a development
workstation or in CI — neither is a qualified installation, and none of these entries closes
DOC-001. It records that the suite ran and what it said, nothing more.

## How to append an entry

Run the whole suite, then add one row. Do not record a run you did not watch finish.

```bash
QMS_ITEST_POSTGRES="Host=localhost;Database=ntqams;Username=qams_app;Password=dev-only-local" dotnet test
```

```bash
cd frontend && CHROME_BIN="/c/Program Files (x86)/Google/Chrome/Application/chrome.exe" node node_modules/@angular/cli/bin/ng.js test --watch=false --browsers=ChromeHeadless
```

```bash
cd frontend && node node_modules/@playwright/test/cli.js test
```

Record the **per-suite** numbers, not just a total — a total alone cannot be checked, which is
exactly how two wrong totals reached the commit record (see the note below the table).

---

## Executions

| Date | Commit | Env | Domain | App | Arch | Integ | Func | Backend | FE unit | E2E | Result |
| ---- | ------ | --- | -----: | --: | ---: | ----: | ---: | ------: | ------: | --: | ------ |
| 2026-12-06 | `b8730f8` (run on the working tree immediately before the commit) | dev + throwaway PG 17.2 (`E:\pg-verify`, port 55432, full migration chain from empty; production and test `:5080` untouched) | 579 | 197 | 222 | 36 (+9 skips) | 117 (**1 failed**) | **1151 passed / 1 failed** | 176 | — (not run) | **Not all green — the same single environmental failure** (`StartupSeedingResilienceTests`; doc 28 D-1). URS-171…175 (REVAL-NTQMS-005 rev 1): evidence files and a nonconformance link on a register record, confidential registers behind `confidential-registers.view` (403 `AUTHZ-016`), one-time grant of the register permissions to existing clients' built-in roles, seven more registers (19 in all). Migrations `AddRegisterEvidenceAndNcLink` and `GrantRegisterPermissions` applied from empty and round-tripped; ApiSurface +8 lines reviewed. **Simulated upgrade on real PG: grants after down + up identical to a new client's seed (23 keys, 5 roles); second up changes nothing.** Live API and browser dry run (Arabic) in doc 28 §7. Four follow-up records delivered as registers rather than inside Equipment / QC / PT / Reference Standards (doc 27 O-12) |
| 2026-12-06 | `58ce86c` (run on the working tree immediately before the commit) | dev + throwaway PG 17.2 (`E:\pg-verify`, port 55432, full migration chain from empty; production and test `:5080` untouched) | 583 | 206 | 222 | 37 (+8 skips) | 118 (**1 failed**) | **1166 passed / 1 failed** | 182 | — (not run) | **Not all green — the same single environmental failure** (`StartupSeedingResilienceTests`; doc 28 D-1). URS-176…177 (REVAL-NTQMS-005 rev 2): the four follow-up registers are raised against a real instrument, QC run, PT plan or reference standard (REG-049…053) and listed on its page; closes doc 27 O-12. Migration `AddRegisterSourceLink` applied from empty and round-tripped; two CHECK constraints observed rejecting bad rows; ApiSurface +4 lines reviewed. **Simulated upgrade: exactly four definitions gained version 2, a second start added none.** Live API and browser dry run in doc 28 §8; browser coverage partial (D-8). |
| 2026-12-06 | `bf6111a` (run on the working tree immediately before the commit) | dev + throwaway PG 17.2 (`E:pg-verify`, port 55432, full migration chain from empty; production and test `:5080` untouched) | 594 | 215 | 223 | 38 (+9 skips) | 123 (**1 failed**) | **1193 passed / 1 failed** | 187 | — (not run) | **Not all green — the same single environmental failure** (`StartupSeedingResilienceTests`; doc 30 D-1). URS-178…183 (REVAL-NTQMS-006): observation audits — five shipped tools, opportunities / compliant per criterion, compliance by unit and month, void with reason, indicator measurement from audits, new permission module with upgrade grant. Migrations `AddObservationAudits` and `GrantObservationAuditPermissions` applied from empty and round-tripped; CHECK constraints observed rejecting bad rows; ApiSurface +14 lines reviewed. **No browser run and no live API run for this delta (doc 30 D-2); the upgrade grant ran against a database with no clients (D-3).** |
| 2026-12-06 | `8fcf2a8` (run on the working tree immediately before the commit) | dev + throwaway PG 17.2 (`E:\pg-verify`, port 55432, full migration chain from empty; production and test `:5080` untouched) | 575 | 191 | 218 | 35 (+9 skips) | 115 (**1 failed**) | **1134 passed / 1 failed** | 174 | — (not run) | **Not all green — the same single environmental failure** (`StartupSeedingResilienceTests`, port 5433 occupied on this host; doc 28 D-1). URS-165…170 (REVAL-NTQMS-005, doc 27): register engine — versioned trilingual register definitions, twelve shipped registers, records validated against their definition, one-stage-at-a-time pipeline with send-back / close / void, closed records frozen by `frozen_immutability`, new permission module `registers`, 13 menu pages placed in the NT Standard / GAHAR / WHO / ISO views, register screens. Migration `AddRegisterEngine` applied from empty and round-tripped; `deploy/migrations.sql` regenerated; ApiSurface +20 lines reviewed. Live API run and browser dry run (EN + AR) in doc 28 §3–4; a rendering defect found in the browser was fixed before the commit (doc 27 O-9). **Upgrade gap: existing tenants' roles do not gain `registers.*` (doc 27 O-3).** |
| 2026-12-05 | `79ce523` (+ `MenuViewEndpointTests`, pending commit) | dev + throwaway PG 17.2 (`E:\pg-verify`, port 55432, full migration chain from empty; production and test `:5080` untouched) | 553 | 181 | 210 | 33 (+9 skips) | 110 (**1 failed**) | **1087 passed / 1 failed** | 168 | — (not run) | **Not all green — the same single environmental failure** (`StartupSeedingResilienceTests`, port 5433 occupied on this host; doc 26 D-1). URS-159…164 (REVAL-NTQMS-004, doc 25): server-resolved menu from a page catalogue, system menu views NT Standard / GAHAR / WHO / ISO, per-client view assignment, per-client menu arrangement and naming by the platform administrator (reason, revision, reset), client names in heading / help / manual / privilege matrix. Migrations `AddMenuView`, `AddTenantNavigation`, `AddClientMenuCustomization` applied from empty and round-tripped; `deploy/migrations.sql` identical to a fresh script; ApiSurface +12 lines reviewed. Domain / App / Arch / Integ and the first functional run (106 passed / 1 failed) were at clean `79ce523`; the functional count shown is the re-run after adding `MenuViewEndpointTests` (+4). Karma and the production build were run on the `79ce523` tree before it was committed. Live API dry run in doc 26 §3; **no browser execution** (doc 26 D-2) |
| 2026-10-17 | (pending commit, branch `feature/aq-precision-ep05-ep15` off `5205de1`) | dev + throwaway PG 17.2 (`E:\pg-verify`, port 55432; production untouched) | 510 | 165 | 202 | 34 (+8 skips) | 106 (**1 failed**) | **1017 passed / 1 failed** | 142 | — (not run) | **Not all green — same single environmental failure as 2026-10-16** (`StartupSeedingResilienceTests`, port 5433 occupied on this host; doc 24 D-1). URS-157/158 (REVAL-NTQMS-003 rev 1): manufacturer reproducibility claim + single-site consistency check; EP05-A3 multi-site design (site labels, between-site component, reproducibility SD with Satterthwaite df/CI/UVL) on a generic balanced nested ANOVA. Migration `PrecisionReproducibility` executed Up → Down → Up. API surface unchanged; FE prod build clean. Live: doc 24 §5 (3 × 5 × 5 study matched an independent recomputation exactly) |
| 2026-10-16 | (pending commit, branch `feature/aq-precision-ep05-ep15` off `8669ec9`) | dev + throwaway PG 17.2 (`E:\pg-verify`, port 55432, full migration chain from empty; production `:5000` and test `:5080` untouched) | 504 | 164 | 202 | 34 (+8 skips) | 106 (**1 failed**) | **1010 passed / 1 failed** | 141 | — (not run) | **Not all green.** URS-150…156 (REVAL-NTQMS-003, doc 23): EP05 days × runs nested ANOVA, measurement conditions + coverage, EP15 UVL + 95 % χ² CIs + Satterthwaite df, multi-level series, signed-off within-lab CV → MU u(Rw) / sigma with tenant-composite FKs, PT between-lab context, Method Validation per-level precision (V-D1). Migration `PrecisionEp05Ep15Gaps` executed Up → Down → Up. The one functional failure is `StartupSeedingResilienceTests.An_unreachable_database_defers_the_seeding_instead_of_throwing`: it expects nothing on `localhost:5433`, but this host runs another PostgreSQL there (28P01) — environmental and unrelated (doc 24 D-1). ApiSurface +6 reviewed; FE prod build clean. Live: doc 24 §3 |
| 2026-08-29 | `abcc881` | dev + throwaway PG 17.2 (`E:\pg-verify`, port 55432, full 80-migration chain; production untouched) | 450 | 142 | 192 | 30 (+9 skips) | 106 | **920** | 133 | — (not run) | All green — HQMS audit-remediation batch complete (B-01, M-05, M-07, M-08, M-10, M-11, M-12 code, M-14, M-16…M-20, N-04, N-05; commits `04a92ef…abcc881`, one per finding, each red-first). Six schema migrations executed Down/Up on the throwaway. The 9 integration skips are environment-conditional (runtime-role/superuser checks not applicable on the throwaway instance). Basis for REVAL-NTQMS-002 (doc 20) |
| 2026-08-08 | (pending commit) | dev + real PG | 254 | 102 | 33 | 33 (+1 skip) | 93 | **515** | 95 | — (not run) | All green (URS-133/134 Mail Management + HTML email: new `TenantMailSettings` tenant table (FORCE RLS + hex CHECK, round-tripped), `GET`/`PUT /api/notifications/mail-settings` gated `notifications.manage`; `HtmlEmailTemplate` branded/escaped + `EmailMessage` port + per-tenant sender identity in `NotificationDispatcher`. `TenantMailSettingsTests` +9, `HtmlEmailTemplateTests` +3, `MailSettingsRlsTests` +2 (real-PG isolation), `MailSettingsEndpointTests` +3; ApiSurface +4 reviewed. FE mail-management page + 95 Karma. Live: settings saved (PUT 204) and persisted across reload) |
| 2026-08-08 | (pending commit) | dev + real PG | 245 | 99 | 33 | 31 (+1 skip) | 90 | **498** | 95 | — (not run) | All green (URS-132 My Tasks unified action centre: live read model `GetMyActionsQuery` unioning task/NC/CAPA/NC-sign/risk/objective/review providers via IAppDbContext; owned-collection providers use owner-then-flatten so they translate on EF InMemory + PG; `GET /api/tasks/my-actions`. `MyActionsHandlerTests` +1 (InMemory, 6 categories), `MyActionsTests` +2 (real-pipeline); ApiSurface +2 reviewed. FE tasks page reworked to grouped feed + 95 Karma. Live: grouped feed renders, inline Complete/Done, SLA editor retained) |
| 2026-08-08 | (pending commit) | dev + real PG | 245 | 98 | 33 | 31 (+1 skip) | 88 | **495** | 95 | — (not run) | All green (URS-131 User Manual PDF: `ToManualPdf` QuestPDF renderer — cover coverage-by-section chart, linked TOC with page numbers (Section/SectionLink/BeginPageNumberOfSection), per-topic numbered progress bars + steps + usage; `POST /api/exports/manual.pdf` auth-only, EXPORT-003 ceiling. `ExportServiceTests` +1, `ManualExportTests` +3 (real-pipeline 200/422/401); ApiSurface +2 reviewed. FE prod build + 95 Karma. Live: button → POST 200, 78 KB PDF) |
| 2026-08-08 | (pending commit) | dev + real PG | 245 | 97 | 33 | 31 (+1 skip) | 85 | **491** | 95 | — (not run) | All green (URS-130 Quality Analytics report: branded QuestPDF renderer — score gauge, weighted-component progress bars, Pareto bars, 5×5 risk heat-matrix — + multi-sheet ClosedXML workbook; `GET /api/exports/quality-analytics.pdf\|.xlsx` gated `reports.export`. `ExportServiceTests` +4 (full + empty DTO render), `QualityAnalyticsExportTests` +3 (real-pipeline 200/401); ApiSurface +4 reviewed. FE prod build clean. Live: both GETs 200, 67 KB PDF / 17.5 KB XLSX from demo-lab) |
| 2026-08-08 | (pending commit) | dev + real PG | 245 | 93 | 33 | 31 (+1 skip) | 82 | **484** | 95 | — (not run) | All green (URS-129 NC re-open: `Nonconformance.Reopen` Closed→ActionPlan + reason + `NcReopened`; `ReopenNcCommand` signing ceremony reusing `nc.sign`; migration `AddNcReopenReason`. Domain +3, App `ReopenNcSigningTests` +3; ApiSurface +2 reviewed. Full backend suite watched finish on real PG; FE prod build + 95 Karma green) |
| 2026-08-07 | 904710d | dev + real PG | 242 | 90 | 33 | 31 (+1 skip) | 82 | **478** | 95 | 6 | All green — full suite incl. e2e, run to validate the deploy-remediation series (SET LOCAL RLS-bypass, `UseWindowsService`, harden-runtime-role/`ref`, deploy-doc role fixes). Integration round-trip + `RegulatedFlowRealDatabaseTests` on real PG green; the migration-source edit round-trips. Counts unchanged from the RISK-03 baseline (no tests added) |
| 2026-08-07 | (pending commit) | dev + real PG | 242 | 90 | 33 | 31 (+1 skip) | 82 | **478** | 95 | — (not run) | All green (RISK-03 close-out: PtPlan manifest endpoint+display; periodic-review completion signing — audit-trail-review + access-review, new compliance.sign key; document-detail migrated to shared e-sign dialog. AccessReviewSigningTests +2; ApiSurface +2 PtPlan signatures routes, reviewed) |
| 2026-08-06 | (pending commit) | dev + real PG | 242 | 88 | 33 | 31 (+1 skip) | 82 | **476** | 95 | — (not run) | All green (RISK-03 AQ manifest endpoints: 13 GET /api/<study>/{id}/signatures added; ApiSurface snapshot regenerated +26 routes, reviewed) |
| 2026-08-06 | (pending commit) | dev + real PG | 242 | 88 | 33 | 31 (+1 skip) | 82 | **476** | 95 | — (not run) | All green (RISK-03 borderline gates frontend: supplier/competency/conflict/test-auth UIs wired to the e-sign dialog; prod build + karma green) |
| 2026-08-06 | (pending commit) | dev + real PG | 242 | 88 | 33 | 31 (+1 skip) | 82 | **476** | 95 | — (not run) | All green (RISK-03 borderline gates backend: supplier/conflict/competency/test-auth signing ceremonies + suppliers.sign & conflicts.sign catalogue keys; role/catalog tests green) |
| 2026-08-06 | (pending commit) | dev + real PG | 242 | 88 | 33 | 31 (+1 skip) | 82 | **476** | 95 | — (not run) | All green (RISK-03 review-close gate: ManagementReview.Close signing ceremony, backend+frontend; live positive-mint proof MRV:{id} on real PG) |
| 2026-08-06 | (pending commit) | dev + real PG | 242 | 88 | 33 | 31 (+1 skip) | 82 | **476** | 95 | — (not run) | All green (RISK-03 PtPlan gate: new proficiency-testing.sign catalogue key + approve signing ceremony, backend+frontend; role/catalog tests green) |
| 2026-08-06 | (pending commit) | dev + real PG | 242 | 88 | 33 | 31 (+1 skip) | 82 | **476** | 95 | — (not run) | All green (RISK-03 non-AQ frontend: NC-close, audit, QP, change UIs wired to the e-sign dialog; prod build + karma green) |
| 2026-08-06 | (pending commit) | dev + real PG | 242 | 88 | 33 | 31 (+1 skip) | 82 | **476** | 95 | — (not run) | All green (RISK-03 non-AQ backend: NC-close, audit sign-off, QP approve, change approve e-signature ceremonies) |
| 2026-08-06 | (pending commit) | dev + real PG | 242 | 85 | 33 | 31 (+1 skip) | 82 | **473** | 95 | — (not run) | All green (RISK-03 AQ frontend: 13 sign-off UIs wired to the e-sign dialog; prod build + karma green) |
| 2026-08-06 | (pending commit) | dev + real PG | 242 | 85 | 33 | 31 (+1 skip) | 82 | **473** | 95 | — (not run) | All green (RISK-03 AQ batch backend: 13 analytical sign-off e-signature ceremonies) |
| 2026-08-06 | (pending commit) | dev + real PG | 242 | 81 | 33 | 31 (+1 skip) | 82 | **469** | 95 | — (not run) | All green (RISK-03 pilot: NC-verify e-signature ceremony + reusable e-sign components) |
| 2026-08-01 | (pending commit) | dev + real PG | 242 | 72 | 33 | 31 (+1 skip) | 82 | **460** | 87 | 6 | All green (six-item set + admin-issued PIN + equipment tabs/certificate) |
| 2026-08-01 | `b3f0cea` | dev + real PG | 237 | 72 | 33 | 31 (+1 skip) | 82 | **455** | 81 | — | All green (Quality Analytics) |
| 2026-08-01 | `063f98f` | dev + real PG | 228 | 72 | 33 | 31 (+1 skip) | 82 | **446** | 76 | 6 | **All green** |
| 2026-08-01 | `4be6b27` | dev + real PG | 228 | 72 | 33 | 31 (+1 skip) | 82 | **446** | 76 | 6 | All green |
| 2026-08-01 | `4be6b27` | dev + real PG | 228 | 72 | 33 | 31 (+1 skip) | 82 | **446** | 76 | 6 | All green (VER-001 tests added) |
| 2026-08-01 | `84d4ca7` | dev + real PG | 228 | 72 | 33 | 31 (+1 skip) | 78 | **442** | — | — | All green |
| 2026-07-31 | `647e70c` | dev + real PG | 228 | 72 | 33 | 31 (+1 skip) | 77 | **441** | — | — | All green |
| 2026-07-31 | `089fdf6` | dev + real PG | 228 | 72 | 24 | 31 (+1 skip) | 77 | **432** | — | — | All green |
| 2026-07-31 | `fdc08df` | dev + real PG | 228 | 72 | 24 | 31 (+1 skip) | 77 | **432** | — | — | All green (Phase 5) |
| 2026-07-31 | `9e7c3eb` | dev + real PG | 228 | 72 | 24 | 31 (+1 skip) | 77 | **432** | — | — | All green (Phase 4) |
| 2026-07-31 | `ea9eb24` | dev + real PG | 228 | 72 | 24 | 23 | 77 | **424** | — | — | All green (Phase 3) |
| 2026-07-31 | `8be2c13` | dev + real PG | 228 | 72 | 24 | 22 | 77 | **423** | — | — | All green (Phase 2) |
| 2026-07-31 | `28ba880` | dev + real PG | 228 | 72 | 24 | 18 | 77 | **419** | 76 | — | All green (Phase 1) |

CI additionally runs the backend suite against a **clean, freshly migrated PostgreSQL** on every
push; those runs are green for every commit listed above. A CI run is stronger evidence than a
developer machine for schema work, because it proves the migrations apply from nothing.

### Correction — two commit messages carry wrong totals

`647e70c` states "435 backend tests green" and `84d4ca7` states "436". Both are wrong: the
per-suite counts observed in those runs sum to **441** and **442** respectively. The runs were
green and the per-suite numbers were correct; only the totals in the prose were carried forward
stale. The table above records the arithmetic that the per-suite figures actually support.

This is a small error, and it is the first thing this log caught — which is the argument for
recording per-suite numbers rather than a single total that nobody can check.

---

## Suite composition

| Suite | Runs against | Notes |
| ----- | ------------ | ----- |
| Domain unit | in-process | Pure aggregate/invariant tests |
| Application unit | in-process, EF InMemory | Handlers, behaviours, policies |
| Architecture | compiled assemblies + source | Module boundaries, command policies, the `user_account` query-bound guard |
| Integration | **real PostgreSQL** | RLS isolation, immutability triggers, CHECK domains, migration round-trip. Skips if no server; 1 case skips when its table has no rows |
| WebApi functional | real HTTP host | 78 on EF InMemory; **4 on real PostgreSQL** (`RegulatedFlowRealDatabaseTests`, closing VER-001) |
| Frontend unit | ChromeHeadless | Angular components/services |
| E2E | live stack | Playwright, requires API + SPA running |

**Environment caveat.** The integration and real-database functional suites need a migrated
PostgreSQL. They **skip rather than fail** when none is reachable — so a green local run without
a database proves less than the count suggests. Read the skip count, not only the pass count.
