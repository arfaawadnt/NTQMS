import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TenantsApiService } from '../../core/api/tenants-api.service';
import { I18nService, Lang } from '../../core/i18n.service';
import { ClientNavigation, MenuLabel, NavigationMenuItem } from '../../core/models';
import { PageHeaderComponent } from '../../shared/ui/page-header.component';

/** The three name fields of a module or page while it is being edited (empty = not written). */
interface DraftLabel { en: string; ar: string; fr: string; }

/** A page in the designer. */
interface DraftItem {
  page: string;
  /** i18n key of the name the page has when the client does not rename it. */
  labelKey: string;
  label: DraftLabel;
  /** True while the page's name fields are open. */
  renaming: boolean;
}

/** A module in the designer. */
interface DraftGroup {
  key: string;
  /** i18n key of the view's name for the module; null for a module only this client has. */
  labelKey: string | null;
  label: DraftLabel;
  items: DraftItem[];
}

const LANGS: readonly Lang[] = ['en', 'ar', 'fr'];

/**
 * Platform administration: one client's menu. Modules and pages can be renamed
 * in three languages, reordered, moved between modules, hidden or brought back,
 * and new modules added. The whole arrangement is saved at once with a reason.
 *
 * Only the menu changes — a hidden page is not blocked, and routes, permissions
 * and records are untouched. PlatformAdmin-only, mirroring the backend gate.
 */
@Component({
    selector: 'qams-menu-designer',
    changeDetection: ChangeDetectionStrategy.OnPush,
    imports: [RouterLink, PageHeaderComponent],
    template: `
    <qams-page-header [title]="title()" [subtitle]="i18n.t('menuDesigner.subtitle')">
      <a routerLink="/platform/tenants">{{ i18n.t('menuDesigner.back') }}</a>
    </qams-page-header>

    @if (error()) { <div class="error" role="alert">{{ error() }}</div> }
    @if (notice()) { <div class="card ok-note" role="status">{{ notice() }}</div> }

    @if (loading() && !client()) {
      <p class="muted">{{ i18n.t('common.loading') }}</p>
    } @else if (client(); as c) {
      <div class="card facts">
        <span>{{ i18n.t('tenants.menuView') }}: <b>{{ c.viewName }}</b></span>
        <span class="tag">{{ i18n.t(c.isCustomized ? 'menuDesigner.customised' : 'menuDesigner.asShipped') }}</span>
        @if (dirty()) { <span class="tag warn">{{ i18n.t('menuDesigner.unsaved') }}</span> }
      </div>

      <div class="columns">
        <div class="modules">
          @for (g of groups(); track g.key; let gi = $index) {
            <section class="card module">
              <header>
                <div class="names">
                  <div class="default">{{ groupName(g) }}</div>
                  <div class="langs">
                    @for (lang of langs; track lang) {
                      <input [attr.aria-label]="i18n.t('menuDesigner.moduleName') + ' ' + lang.toUpperCase()"
                             [attr.dir]="lang === 'ar' ? 'rtl' : 'ltr'" [placeholder]="lang.toUpperCase()"
                             maxlength="100" [value]="g.label[lang]"
                             (input)="nameGroup(gi, lang, $any($event.target).value)" />
                    }
                  </div>
                </div>
                <div class="tools">
                  <button type="button" class="icon" [disabled]="gi === 0" (click)="moveGroup(gi, -1)"
                          [attr.aria-label]="i18n.t('menuDesigner.moveUp') + ': ' + groupName(g)">↑</button>
                  <button type="button" class="icon" [disabled]="gi === groups().length - 1" (click)="moveGroup(gi, 1)"
                          [attr.aria-label]="i18n.t('menuDesigner.moveDown') + ': ' + groupName(g)">↓</button>
                  <button type="button" class="secondary small" [disabled]="g.items.length > 0 || groups().length === 1"
                          (click)="removeGroup(gi)">{{ i18n.t('menuDesigner.removeModule') }}</button>
                </div>
              </header>

              @if (g.items.length === 0) { <p class="muted">{{ i18n.t('menuDesigner.emptyModule') }}</p> }
              <ul>
                @for (item of g.items; track item.page; let ii = $index) {
                  <li>
                    <div class="row">
                      <span class="page">{{ itemName(item) }}</span>
                      <button type="button" class="icon" [disabled]="ii === 0" (click)="moveItem(gi, ii, -1)"
                              [attr.aria-label]="i18n.t('menuDesigner.moveUp') + ': ' + itemName(item)">↑</button>
                      <button type="button" class="icon" [disabled]="ii === g.items.length - 1" (click)="moveItem(gi, ii, 1)"
                              [attr.aria-label]="i18n.t('menuDesigner.moveDown') + ': ' + itemName(item)">↓</button>
                      <select [attr.aria-label]="i18n.t('menuDesigner.moveTo') + ': ' + itemName(item)"
                              (change)="moveItemTo(gi, ii, $any($event.target).value); $any($event.target).value = ''">
                        <option value="">{{ i18n.t('menuDesigner.moveTo') }}</option>
                        @for (target of groups(); track target.key) {
                          @if (target.key !== g.key) { <option [value]="target.key">{{ groupName(target) }}</option> }
                        }
                      </select>
                      <button type="button" class="secondary small" (click)="toggleRename(gi, ii)">
                        {{ i18n.t('menuDesigner.rename') }}
                      </button>
                      @if (isRequired(item.page)) {
                        <span class="tag" [attr.title]="i18n.t('menuDesigner.requiredHelp')">{{ i18n.t('menuDesigner.required') }}</span>
                      } @else {
                        <button type="button" class="secondary small" (click)="hide(gi, ii)">{{ i18n.t('menuDesigner.hide') }}</button>
                      }
                    </div>
                    @if (item.renaming) {
                      <div class="langs rename">
                        <span class="muted">{{ i18n.t('menuDesigner.defaultName') }}: {{ i18n.t(item.labelKey) }}</span>
                        @for (lang of langs; track lang) {
                          <input [attr.aria-label]="itemName(item) + ' ' + lang.toUpperCase()"
                                 [attr.dir]="lang === 'ar' ? 'rtl' : 'ltr'" [placeholder]="lang.toUpperCase()"
                                 maxlength="100" [value]="item.label[lang]"
                                 (input)="nameItem(gi, ii, lang, $any($event.target).value)" />
                        }
                      </div>
                    }
                  </li>
                }
              </ul>
            </section>
          }
          <button type="button" class="secondary" (click)="addGroup()">{{ i18n.t('menuDesigner.addModule') }}</button>
        </div>

        <aside>
          <section class="card">
            <h2>{{ i18n.t('menuDesigner.hidden') }}</h2>
            <p class="muted">{{ i18n.t('menuDesigner.hiddenHelp') }}</p>
            @if (hidden().length === 0) { <p class="muted">{{ i18n.t('menuDesigner.noneHidden') }}</p> }
            <ul>
              @for (item of hidden(); track item.page; let hi = $index) {
                <li class="row">
                  <span class="page">{{ itemName(item) }}</span>
                  <select [attr.aria-label]="i18n.t('menuDesigner.addTo') + ': ' + itemName(item)"
                          (change)="unhide(hi, $any($event.target).value)">
                    <option value="">{{ i18n.t('menuDesigner.addTo') }}</option>
                    @for (target of groups(); track target.key) { <option [value]="target.key">{{ groupName(target) }}</option> }
                  </select>
                </li>
              }
            </ul>
          </section>

          <section class="card">
            <label for="menu-reason">{{ i18n.t('menuDesigner.reason') }}</label>
            <textarea id="menu-reason" rows="3" maxlength="500" [value]="reason()"
                      (input)="reason.set($any($event.target).value)"></textarea>
            <div class="hint">{{ i18n.t('menuDesigner.reasonHelp') }}</div>
            <div class="actions">
              <button type="button" [disabled]="!canSave()" (click)="save()">{{ i18n.t('menuDesigner.save') }}</button>
              <button type="button" class="secondary" [disabled]="!canReset()" (click)="reset()">
                {{ i18n.t('menuDesigner.reset') }}
              </button>
            </div>
          </section>
        </aside>
      </div>
    }
  `,
    styles: [`
    .columns { display: grid; grid-template-columns: minmax(0, 2fr) minmax(260px, 1fr); gap: 1rem; align-items: start; }
    @media (max-width: 900px) { .columns { grid-template-columns: 1fr; } }
    .facts { display: flex; flex-wrap: wrap; gap: .75rem; align-items: center; margin-bottom: 1rem; }
    .module { margin-bottom: 1rem; }
    .module header { display: flex; justify-content: space-between; gap: 1rem; align-items: flex-start; }
    .default { font-weight: 700; margin-bottom: .35rem; }
    .langs { display: flex; flex-wrap: wrap; gap: .35rem; align-items: center; }
    .langs input { width: 11rem; }
    .rename { margin: .35rem 0 .5rem; }
    .tools, .row, .actions { display: flex; flex-wrap: wrap; gap: .35rem; align-items: center; }
    .actions { margin-top: .75rem; }
    ul { list-style: none; margin: .5rem 0 0; padding: 0; }
    li { padding: .3rem 0; border-top: 1px solid var(--nt-border, rgba(0, 0, 0, .1)); }
    .page { flex: 1 1 12rem; min-width: 0; }
    h2 { margin: 0 0 .35rem; font-size: 1rem; }
    button, select { width: auto; }
    button.icon { min-width: 2rem; padding-inline: .4rem; }
    button.small { padding-block: .2rem; font-size: .8rem; }
    select { max-width: 12rem; }
    textarea { width: 100%; }
    .tag {
      padding: .1rem .5rem; border-radius: 999px; font-size: .7rem; font-weight: 600;
      border: 1px solid currentColor; opacity: .75;
    }
    .tag.warn { color: var(--nt-amber, #b26a00); opacity: 1; }
    .ok-note {
      margin-bottom: 1rem; color: var(--nt-green);
      background: rgba(24, 128, 56, .08); border-color: rgba(24, 128, 56, .3);
    }
  `]
})
export class MenuDesignerComponent implements OnInit {
  readonly i18n = inject(I18nService);
  private readonly api = inject(TenantsApiService);
  private readonly route = inject(ActivatedRoute);

  readonly langs = LANGS;
  readonly client = signal<ClientNavigation | null>(null);
  readonly groups = signal<DraftGroup[]>([]);
  readonly hidden = signal<DraftItem[]>([]);
  readonly reason = signal('');
  readonly loading = signal(false);
  readonly error = signal('');
  readonly notice = signal('');
  readonly dirty = signal(false);

  readonly title = computed(() => {
    const name = this.client()?.clientName;
    return name ? `${this.i18n.t('menuDesigner.title')} — ${name}` : this.i18n.t('menuDesigner.title');
  });

  /** A save needs a change, a reason, and every new module named in English. */
  readonly canSave = computed(() =>
    !this.loading() && this.dirty() && this.reason().trim().length > 0
    && this.groups().every((g) => g.labelKey !== null || g.label.en.trim().length > 0));

  readonly canReset = computed(() =>
    !this.loading() && (this.client()?.isCustomized ?? false) && this.reason().trim().length > 0);

  private get clientId(): string { return this.route.snapshot.paramMap.get('id') ?? ''; }

  ngOnInit(): void { void this.load(); }

  async load(): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    try {
      const navigation = await firstValueFrom(this.api.clientNavigation(this.clientId));
      this.client.set(navigation);
      this.groups.set(navigation.groups.map((g) => ({
        key: g.key, labelKey: g.labelKey, label: this.draft(g.label), items: g.items.map((i) => this.item(i)),
      })));
      this.hidden.set(navigation.hidden.map((i) => this.item(i)));
      this.reason.set('');
      this.dirty.set(false);
    } catch (err) {
      this.error.set(this.describe(err));
    } finally {
      this.loading.set(false);
    }
  }

  /** The name a module shows now: the client's own if written, else the view's. */
  groupName(group: DraftGroup): string {
    return this.i18n.label(this.written(group.label), group.labelKey) || this.i18n.t('menuDesigner.newModule');
  }

  itemName(item: DraftItem): string {
    return this.i18n.label(this.written(item.label), item.labelKey);
  }

  isRequired(page: string): boolean {
    return this.client()?.alwaysOffered.includes(page) ?? false;
  }

  nameGroup(gi: number, lang: Lang, text: string): void {
    this.change((groups) => { groups[gi].label[lang] = text; });
  }

  nameItem(gi: number, ii: number, lang: Lang, text: string): void {
    this.change((groups) => { groups[gi].items[ii].label[lang] = text; });
  }

  toggleRename(gi: number, ii: number): void {
    this.change((groups) => { groups[gi].items[ii].renaming = !groups[gi].items[ii].renaming; }, false);
  }

  moveGroup(gi: number, by: number): void {
    this.change((groups) => { this.swap(groups, gi, gi + by); });
  }

  moveItem(gi: number, ii: number, by: number): void {
    this.change((groups) => { this.swap(groups[gi].items, ii, ii + by); });
  }

  moveItemTo(gi: number, ii: number, targetKey: string): void {
    if (!targetKey) { return; }
    this.change((groups) => {
      const [item] = groups[gi].items.splice(ii, 1);
      groups.find((g) => g.key === targetKey)?.items.push(item);
    });
  }

  hide(gi: number, ii: number): void {
    this.change((groups, hidden) => {
      const [item] = groups[gi].items.splice(ii, 1);
      hidden.push({ ...item, label: { en: '', ar: '', fr: '' }, renaming: false });
    });
  }

  unhide(hi: number, targetKey: string): void {
    if (!targetKey) { return; }
    this.change((groups, hidden) => {
      const [item] = hidden.splice(hi, 1);
      groups.find((g) => g.key === targetKey)?.items.push(item);
    });
  }

  addGroup(): void {
    this.change((groups) => {
      let n = 1;
      while (groups.some((g) => g.key === `custom-${n}`)) { n++; }
      groups.push({ key: `custom-${n}`, labelKey: null, label: { en: '', ar: '', fr: '' }, items: [] });
    });
  }

  /** Only an empty module can be removed, so no page disappears by accident. */
  removeGroup(gi: number): void {
    this.change((groups) => {
      if (groups[gi].items.length === 0 && groups.length > 1) { groups.splice(gi, 1); }
    });
  }

  async save(): Promise<void> {
    const client = this.client();
    if (!client || !this.canSave()) { return; }
    await this.send(
      () => firstValueFrom(this.api.saveClientNavigation(client.clientId, {
        groups: this.groups().map((g) => ({
          key: g.key,
          label: this.written(g.label),
          items: g.items.map((i) => ({ page: i.page, label: this.written(i.label) })),
        })),
        hidden: this.hidden().map((i) => i.page),
        reason: this.reason().trim(),
        revision: client.revision,
      })),
      'menuDesigner.saved');
  }

  async reset(): Promise<void> {
    const client = this.client();
    if (!client || !this.canReset()) { return; }
    await this.send(
      () => firstValueFrom(this.api.resetClientNavigation(client.clientId, {
        reason: this.reason().trim(), revision: client.revision,
      })),
      'menuDesigner.resetDone');
  }

  private async send(request: () => Promise<void>, doneKey: string): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    this.notice.set('');
    try {
      await request();
      await this.load();
      this.notice.set(this.i18n.t(doneKey));
    } catch (err) {
      this.error.set(this.describe(err));
    } finally {
      this.loading.set(false);
    }
  }

  /** Applies an edit to a copy of the draft, so every change is a new signal value. */
  private change(edit: (groups: DraftGroup[], hidden: DraftItem[]) => void, marksDirty = true): void {
    const groups = this.groups().map((g) => ({
      ...g, label: { ...g.label }, items: g.items.map((i) => ({ ...i, label: { ...i.label } })),
    }));
    const hidden = this.hidden().map((i) => ({ ...i, label: { ...i.label } }));
    edit(groups, hidden);
    this.groups.set(groups);
    this.hidden.set(hidden);
    if (marksDirty) {
      this.dirty.set(true);
      this.notice.set('');
    }
  }

  private swap<T>(list: T[], from: number, to: number): void {
    if (to < 0 || to >= list.length) { return; }
    [list[from], list[to]] = [list[to], list[from]];
  }

  private item(source: NavigationMenuItem): DraftItem {
    return { page: source.page, labelKey: source.labelKey, label: this.draft(source.label), renaming: false };
  }

  private draft(label: MenuLabel | null | undefined): DraftLabel {
    return { en: label?.en ?? '', ar: label?.ar ?? '', fr: label?.fr ?? '' };
  }

  /** The name as it is sent: blank languages dropped, null when nothing was written. */
  private written(label: DraftLabel): MenuLabel | null {
    const en = label.en.trim(), ar = label.ar.trim(), fr = label.fr.trim();
    return en || ar || fr ? { en: en || null, ar: ar || null, fr: fr || null } : null;
  }

  private describe(err: unknown): string {
    if (err instanceof HttpErrorResponse) {
      const problem = err.error as { detail?: string; title?: string } | null;
      return problem?.detail ?? problem?.title ?? `Request failed (${err.status}).`;
    }
    return 'Unexpected error.';
  }
}
