# CSV Re-Validation Delta — Menu Views per Client (GAHAR / WHO / ISO) and Client Naming

| Field | Value |
| ----- | ----- |
| Document ID | REVAL-NTQMS-004 (rev 0 — 2026-12-05) |
| System | NT.QAMS — Navigation (sidebar menu), platform control plane (Tenants, Menu Views), User Manual, Roles |
| Baseline validated version | 1.0 (docs 00–05) + REVAL-NTQMS-001 (doc 06) + REVAL-NTQMS-002 (doc 20) + REVAL-NTQMS-003 (doc 23) |
| Scope of this delta | The sidebar menu becomes data instead of code. (1) A server-side page catalogue with stable page keys; the user's menu is resolved by the server. (2) Four system **menu views** — NT Standard, GAHAR, WHO, ISO — each with its own modules, order and names in English, Arabic and French. (3) The platform administrator assigns a view to each client. (4) The platform administrator can rename, reorder, move, hide and add modules in **one client's** menu, with a mandatory reason, and reset it. (5) A renamed page carries its name into the page heading, help, the User Manual and the privilege matrix. Commits `3fdfaf0`, `e123fa3`, `79ce523` on `origin/dev`; migrations `20261205090042_AddMenuView`, `20261205150915_AddTenantNavigation`, `20261205153016_AddClientMenuCustomization`. **Not deployed to production.** |
| Parent | VMP-NTQMS-001; URS-NTQMS-001; RTM-NTQMS-001; QP-NTQMS-001; VSR-NTQMS-001; REVAL-NTQMS-001…003 |
| Status | **DRAFT for QA execution.** Engineering-prepared traceability + qualification templates; **QA owns, executes, witnesses, and signs.** Nothing here closes DOC-001. |

> **How to use this document.** Same convention as REVAL-NTQMS-001…003: a *delta* package adding
> requirements `URS-159`…`URS-164`, one IQ check, operational cases, and a VSR addendum. The
> engineering run is recorded in `verification-log.md` (2026-12-05) and the observed output in OQ
> record doc 26. Every execution cell is a **template** until QA executes it.

**Signature block (per executed protocol section):**

| Activity | Name | Signature | Date |
| -------- | ---- | --------- | ---- |
| Prepared by (Engineering) | | | |
| Executed by | | | |
| Reviewed by (QA) | | | |
| Approved by (System Owner) | | | |

---

## Part A — Requirements Traceability Matrix (RTM) delta

Terminology: a **page** is one screen of the tenant application, identified by a stable key
(`fmea`, `nonconformances`, …). A **module** is a sidebar group. A **menu view** is one
arrangement of pages into named modules. A **client** is a tenant. The **platform administrator**
is NT's operator of the control plane; a tenant user — including a tenant administrator — is not.

**The menu is presentation, never access control.** A page left out of a client's menu is hidden,
not protected: its route, its API and its permission checks are unchanged, and a user who holds
the permission can still open it by address. Nothing in this delta adds, removes or changes a
permission key or a permission check on a regulated record.

| URS | Requirement (delta) | Design element(s) | Verification | Status |
| --- | ------------------- | ----------------- | ------------ | ------ |
| URS-159 | The system shall hold a catalogue of every menu page under a **stable page key** with its built-in name, standard module and, where one applies, the permission needed to be offered it. A signed-in tenant user's menu shall be resolved **by the server** from the menu view of the user's client, offering only the pages the user's permissions allow, and omitting a module left empty. The SPA shall mirror the catalogue entry for entry (build fails on drift). If the menu cannot be fetched the SPA shall fall back to the built-in NT Standard arrangement filtered by the user's permissions, so navigation is never lost. | `PageCatalog` (63 pages, 9 standard modules), `StandardMenuView` (`Domain/Navigation`); `GetMyNavigationQuery` / `MenuViewProjection` (`Application/Navigation/NavigationSlice.cs`); `GET /api/navigation` (authenticated); SPA `core/page-catalogue.ts`, `NavigationService` | AUTO `MenuViewTests` (9), `NavigationHandlerTests` (standard menu in order; pages needing a missing permission not offered; not-found without a seeded view), `PageCatalogueParityTests` (3), `MenuViewEndpointTests.The_menu_needs_a_signed_in_user`; Karma `navigation.service.spec.ts` (server order, unknown page key skipped, fallback); OQ-MNV-01 | Template |
| URS-160 | The platform shall ship four **system menu views** — NT Standard, GAHAR, WHO (the twelve Quality System Essentials) and ISO (clauses 4–8) — each defining its modules, their order, the pages in each, the view's own names for modules and pages in **English, Arabic and French**, and the pages it leaves out. System views shall be seeded and re-synchronised at start-up (idempotent; a changed definition replaces the stored one and raises its version). A view shall be refused when it names an unknown page, places a page twice, repeats a module key or is empty. The platform administrator shall be able to list the views with their modules, pages and the number of clients on each. | `MenuView` aggregate (MNV-001…011), `SystemMenuViewCatalog` (codes `nt-standard`, `gahar`, `who`, `iso`), `SystemMenuViews.SeedAsync`; table `saas.menu_view` (`ux_menu_view_code`); `GetMenuViewsQuery`; `GET /api/platform/menu-views` (platform administrator); SPA `platform/menu-views` page; 91 i18n entries, each in EN/AR/FR | AUTO `SystemMenuViewCatalogTests`, `MenuViewTests` (9), `NavigationHandlerTests` (seeding twice writes once; view list counts unassigned clients under the standard view), `MenuViewLabelParityTests` (every label key translated EN/AR/FR); Karma `menu-views.component.spec.ts`; IQ-36; OQ-MNV-02 | Template |
| URS-161 | The platform administrator shall assign a menu view to a client when it is provisioned and at any later time; a client with no assignment is on NT Standard. One client's assignment shall not affect another client. An unknown view shall be refused (MNV-021) and, at provisioning, no client shall be created. A tenant user shall be refused (403) on the view list and on assignment. Each assignment shall be recorded as an event in the tamper-evident audit trail. | `TenantNavigation` aggregate (`saas.tenant_navigation`, `ux_tenant_navigation_tenant_id`, FKs to `saas.tenant` and `saas.menu_view`); `AssignClientMenuViewCommand` (`RequireRole(PlatformAdmin)`), `ProvisionTenantCommand.MenuViewCode`, `MenuViewLookup`; `PUT /api/tenants/{id}/menu-view`; event `ClientMenuViewAssigned`; SPA Tenants page view selector | AUTO `NavigationHandlerTests` (WHO client gets its modules/names/hidden pages; another client's assignment does not change this one; reassigning keeps one record; unknown view or client refused), `ProvisionTenantTests`, `SystemMenuViewCatalogTests` (assignment recorded; same view records nothing), `MenuViewEndpointTests` (provisioned on WHO, moved to GAHAR, MNV-021; tenant user 403); Karma `menu-views.component.spec.ts` (Tenants menu-view cases); OQ-MNV-03 | Template |
| URS-162 | The platform administrator shall be able to arrange **one client's** menu on top of its assigned view: rename a module or page in English, Arabic and French; reorder modules and pages; move a page to another module; add a module (which needs an English name); hide a page and bring it back. A **reason is mandatory** and is stored with the change. The arrangement shall be refused when it names an unknown page (MNV-005), places a page twice (MNV-007), repeats a module key (MNV-008), is empty (MNV-009), uses a malformed module key (MNV-030), adds an unnamed module (MNV-031), both places and hides a page (MNV-032), exceeds the name length (MNV-036) or was prepared for another view (MNV-037). **Users, Roles and Security settings can never be hidden** (MNV-033). The change applies to that client only. A tenant user shall be refused (403). | `MenuCustomization`, `MenuResolver`, `MenuCustomizationRules` (`Domain/Navigation/MenuCustomization.cs`); `PageCatalog.AlwaysOffered`; `TenantNavigation.Customize`; `CustomizeClientMenuCommand` (`RequireRole(PlatformAdmin)`) + validator; `GET` / `PUT /api/tenants/{id}/navigation`; columns `overrides` (jsonb), `change_reason`, `base_view_version`; SPA designer `platform/tenants/:id/menu` | AUTO `MenuCustomizationTests`, `NavigationHandlerTests` (saved arrangement changes that client's menu and no other; unknown client refused), `MenuViewEndpointTests` (tenant user 403 on read and save; MNV-033 over HTTP; other client untouched); Karma `menu-designer.component.spec.ts` (7); OQ-MNV-04, OQ-MNV-05 | Template |
| URS-163 | Each saved arrangement shall carry a **revision**; a save or reset prepared from an older revision shall be refused and change nothing (MNV-409). The platform administrator shall be able to **reset** a client to its assigned view, with a mandatory reason; a reset with nothing to reset is refused (MNV-038). Moving a client to another view shall discard the arrangement made for the old view. A page released after a client was customised shall still reach that client, in the module its view keeps it in. Every customisation and reset shall be recorded, with its reason and revision, as an event in the tamper-evident audit trail. | `TenantNavigation.Revision`, `EnsureCurrent`, `ResetToView`, `ChangeTo`; `MenuResolver` (pages not placed and not hidden are appended to their view module); `ResetClientMenuCommand` (`RequireRole(PlatformAdmin)`) + validator; `POST /api/tenants/{id}/navigation/reset`; events `ClientMenuCustomized(ClientId, MenuViewCode, Revision, Reason)`, `ClientMenuReset` | AUTO `MenuCustomizationTests` (reason and revision required; reset recorded; view change drops the arrangement; released page still reaches the client; removed module brought back), `NavigationHandlerTests` (stale save refused and changes nothing; reset gives the view back), `MenuViewEndpointTests` (MNV-409, empty reason 400, reset); OQ-MNV-06, OQ-MNV-07 | Template |
| URS-164 | Where a client's menu names a page differently from the built-in name — through its view or its own arrangement — that name shall be shown (a) as the heading of the page's own list screen (record screens keep their record title), (b) in the title of the page's help panel, (c) in the User Manual, whose sections shall follow the client's own modules, order and names, and whose search shall find the page by the client's name, (d) in the exported User Manual PDF as "client name (built-in name)", and (e) on the page's row of the role privilege matrix as "client name (built-in name)" where the permission module guards exactly one page. A client on the built-in names shall see no change of name. | SPA `NavigationService.clientPageName` / `pageName` / `moduleOf`; `PageHeaderComponent.heading`; `PageHelpComponent.title`; `ManualComponent.arrange` / `printedName`; `RolesComponent.moduleName` (`PAGE_OF_MODULE`). Frontend only — no API or schema change | AUTO Karma `navigation.service.spec.ts` (client name vs built-in), `page-header.component.spec.ts` (3), `manual.component.spec.ts` (4); OQ-MNV-08 | Template |

**Behaviour change disclosed (URS-159).** The sidebar is now drawn from `GET /api/navigation`
instead of a list compiled into the SPA. For a client on NT Standard the modules, pages, order and
names are the same as before this change.

**Behaviour change disclosed (URS-164).** The User Manual's sections now follow the sidebar order
for every client. Before this change they followed the order of the help-content file, which
differed from the sidebar for some pages (for example Integration).

**Authorization.** No new permission key and no change to any existing permission check — **no
tenant upgrade gap**. The four control-plane operations (list views, assign a view, read the
designer, save, reset) are restricted to the platform administrator at the endpoint
(`[Authorize(Roles = PlatformAdmin)]`) and at the command (`RequireRole(PlatformAdmin)`), the same
structural tier the existing Tenants operations use. `GET /api/navigation` needs only a signed-in
user and returns that user's own menu.

**Records and Part 11.** A menu arrangement is configuration, not a regulated record: it is not
signed and not frozen. Accountability is by the mandatory reason, the revision, and the
`ClientMenuViewAssigned` / `ClientMenuCustomized` / `ClientMenuReset` events in the hash-chained
audit trail. `saas.menu_view` and `saas.tenant_navigation` are control-plane tables in the `saas`
schema alongside `saas.tenant`; they are not tenant-scoped tables and carry no RLS policy, and no
tenant user can reach them except through `GET /api/navigation`, which reads only the caller's
own client.

### Open points carried by this delta (not closed by engineering)

| # | Point | Owner |
| - | ----- | ----- |
| O-1 | The GAHAR view's chapter codes and names (APC, PCC, DAS, EFS, IPC, OGM, WFM, IMT, QPI) were written from engineering's reading and have **not been checked against the current GAHAR handbook edition**. The WHO view's module 4 is named "Purchasing & Suppliers" because the product holds no inventory function. | Quality / product owner to confirm before a client is put on the view |
| O-2 | The GAHAR view has no Medication Management module because the product has no such page. | Product owner |
| O-3 | `MNV-409` (stale revision) is returned as **HTTP 422**, not 409: the error mapper gives 409 only to state-transition and database-concurrency exceptions. The refusal itself and its message are correct. | Engineering — decide whether to map it to 409 |
| O-4 | A new shared view (for example JCI or CAP) still requires a code change; only per-client arrangements are data. | Product owner |
| O-5 | The Tenants page does not warn that moving a customised client to another view discards its arrangement (URS-163). | Engineering |
| O-6 | The screens were exercised in a browser by engineering as a dry run, in English and Arabic (doc 26 §6). Not exercised: changing a view from the Tenants selector, a record screen's title, the PDF export, French, and a restricted user's menu. The stale-save refusal is shown in English in the Arabic interface (server text). | QA — OQ-MNV-01…08 |
| O-7 | Privilege-matrix rows for Analytical Quality and Proficiency Testing guard several pages each and keep their built-in names (URS-164 e). A page hidden from a client's menu keeps its User Manual topic under its built-in name. | Accepted limitation — QA to confirm |
| O-8 | IQ numbering: `IQ-35` is used by both doc 20 and doc 23. This delta uses `IQ-36`; the earlier clash is left as found. | QA document control |

---

## Part B — Installation Qualification (IQ) delta

| IQ | Check | Expected |
| -- | ----- | -------- |
| IQ-36 | After applying the three migrations, confirm from the catalogue: tables `saas.menu_view` and `saas.tenant_navigation` exist; unique indexes `ux_menu_view_code` and `ux_tenant_navigation_tenant_id`; foreign keys from `tenant_navigation` to `saas.tenant` and `saas.menu_view`; columns `overrides` (jsonb, nullable), `revision` (integer, not null), `base_view_version`, `change_reason`. Re-run the RLS-parity and identifier-length queries (`ntqms-database` §6). After first start-up, `select code, version from saas.menu_view` returns the four system views. | Tables, indexes, FKs and columns present; RLS violations 0; identifiers > 62 chars 0; four rows `gahar`, `iso`, `nt-standard`, `who`. Engineering observation in doc 26 §2. |

## Part C — Operational Qualification (OQ) delta

Evidence-engine suites: `MenuViewTests`, `SystemMenuViewCatalogTests`, `MenuCustomizationTests`
(domain); `NavigationHandlerTests`, `ProvisionTenantTests` (application); `PageCatalogueParityTests`,
`MenuViewLabelParityTests`, `CommandHandlerScopeTests`, `CommandPolicyTests` (architecture);
`MenuViewEndpointTests`, `ApiSurfaceSnapshotTests` (functional, real pipeline); Karma
`navigation.service`, `menu-views.component`, `menu-designer.component`, `page-header.component`,
`manual.component` specs.

| OQ | Case (witnessed) | Acceptance |
| -- | ---------------- | ---------- |
| OQ-MNV-01 | Sign in as a tenant user of a client on NT Standard, once as an administrator and once as a user with few permissions. | The sidebar shows the nine standard modules in the standard order; the restricted user is not offered pages that need a permission they lack; no module is shown empty. |
| OQ-MNV-02 | As platform administrator open Menu Views; open the layout of each view; switch the language to Arabic and French. | Four views listed with module, page and client counts (NT Standard 9 / 63, GAHAR 11 / 63, WHO 14 / 58, ISO 7 / 57); each layout shows the view's own module and page names in the chosen language, with no raw key text. |
| OQ-MNV-03 | Provision a client on WHO; sign in as its administrator. Move the client to GAHAR, then ISO. Try to assign a view as the tenant administrator (by API). | Menu follows the assigned view each time (WHO: twelve QSE modules, Incidents not offered; GAHAR: Incidents offered); a second client is unchanged; the tenant user's attempt is refused 403. |
| OQ-MNV-04 | As platform administrator open "Menu & naming" for a client. Add a module with an English and an Arabic name, move FMEA into it and rename it, hide Mortality Review, enter a reason, save. Sign in as that client's user and as another client's user. | Save accepted only with a reason; the first client's sidebar shows the new module, the renamed page and no Mortality Review, in English and Arabic; the other client's sidebar is unchanged; the Tenants list tags the first client "Customised". |
| OQ-MNV-05 | In the designer try to hide Users, Roles and Security settings; try to save a new module with no English name. | Each is refused — the three pages show "Always shown" and cannot be hidden; an unnamed module blocks the save. By API, hiding `users` returns 422 `MNV-033`. |
| OQ-MNV-06 | Open the same client's designer in two browser sessions; save in the first, then save in the second without reloading. | The second save is refused with the "changed by someone else" message and the first save is intact. |
| OQ-MNV-07 | Reset the customised client with a reason; then try again with no reason. Inspect the audit trail (DBA-witnessed) for the client's menu events. | The client's menu returns to its view; the reset without a reason is refused; the audit trail holds `ClientMenuViewAssigned`, `ClientMenuCustomized` (with reason and revision) and `ClientMenuReset` in an unbroken hash chain. |
| OQ-MNV-08 | With FMEA renamed for a client (OQ-MNV-04), sign in as that client's administrator: open the FMEA list and one FMEA record; open the page help; open the User Manual, search by the new name and export the PDF; open a role in Roles. | List heading and help title show the client's name; the record screen keeps its record title; the manual lists the page under the client's module and name and finds it by that name; the PDF prints "client name (built-in name)"; the privilege-matrix row prints "client name (built-in name)". A client on built-in names shows no change. |

## Part D — Performance Qualification (PQ) delta

None — no load dimension. A menu is at most 63 pages; resolving it is one indexed read of the
client's navigation row and its view.

## Part E — Validation Summary Report (VSR) addendum

The sidebar menu is now resolved by the server from a menu view assigned to each client. Four
system views (NT Standard, GAHAR, WHO, ISO) ship with their own modules and names in three
languages, and the platform administrator can arrange and name one client's menu with a mandatory
reason, optimistic concurrency and an audit-trail event for every change. The menu remains
presentation only: no permission key or permission check changed. Engineering verification is
green except one pre-existing environment-dependent functional test (doc 26 §5, D-1). The screens
were exercised in a browser by engineering as a dry run only (O-6; doc 26 §6). QA execution of IQ-36 and OQ-MNV-01…08 on a
qualified environment remains open, as do the open points O-1…O-8; DOC-001 and SEC-001 are
unaffected.

## Part F — Execution checklist for QA

- [ ] IQ-36 executed on the qualified environment.
- [ ] OQ-MNV-01…08 executed and witnessed; screenshots attached, including the designer in Arabic (RTL).
- [ ] O-1 decided: GAHAR module codes and names confirmed against the current handbook edition.
- [ ] O-3 and O-5 dispositioned.
- [ ] FRA rows "Menu views" (doc 02) reviewed.
- [ ] Doc 26 reviewed and signed.
