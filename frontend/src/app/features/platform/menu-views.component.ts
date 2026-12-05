import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { TenantsApiService } from '../../core/api/tenants-api.service';
import { I18nService } from '../../core/i18n.service';
import { MenuView } from '../../core/models';
import { PageHeaderComponent } from '../../shared/ui/page-header.component';

/**
 * Platform administration: the menu views a client can be put on (NT Standard
 * and one per accreditation vision), each with its modules and pages as the
 * client's users will see them. Read-only — a client is moved to a view from
 * the Tenants page. PlatformAdmin-only, mirroring the backend gate.
 */
@Component({
    selector: 'qams-menu-views',
    changeDetection: ChangeDetectionStrategy.OnPush,
    imports: [PageHeaderComponent],
    template: `
    <qams-page-header [title]="i18n.t('menuViews.title')" [subtitle]="i18n.t('menuViews.subtitle')" />

    @if (error()) { <div class="error">{{ error() }}</div> }

    @if (loading() && views().length === 0) {
      <p class="muted">{{ i18n.t('common.loading') }}</p>
    } @else if (views().length === 0) {
      <p class="muted">{{ i18n.t('menuViews.empty') }}</p>
    } @else {
      @for (v of views(); track v.id) {
        <section class="card view">
          <header class="view-head">
            <div>
              <h2>{{ v.name }} @if (v.isSystem) { <span class="tag">{{ i18n.t('menuViews.builtIn') }}</span> }</h2>
              <dl class="facts">
                <div><dt>{{ i18n.t('menuViews.code') }}</dt><dd class="code">{{ v.code }}</dd></div>
                <div><dt>{{ i18n.t('menuViews.version') }}</dt><dd>{{ v.version }}</dd></div>
                <div><dt>{{ i18n.t('menuViews.modules') }}</dt><dd>{{ v.groups.length }}</dd></div>
                <div><dt>{{ i18n.t('menuViews.pages') }}</dt><dd>{{ pageCount(v) }}</dd></div>
                <div><dt>{{ i18n.t('menuViews.clients') }}</dt><dd>{{ v.assignedClients }}</dd></div>
              </dl>
            </div>
            <button type="button" class="secondary" [attr.aria-expanded]="isOpen(v.code)" (click)="toggle(v.code)">
              {{ i18n.t(isOpen(v.code) ? 'menuViews.hideLayout' : 'menuViews.showLayout') }}
            </button>
          </header>

          @if (isOpen(v.code)) {
            <div class="layout">
              @for (g of v.groups; track g.key) {
                <div class="module">
                  <h3>{{ i18n.label(g.label, g.labelKey) }}</h3>
                  <ul>
                    @for (item of g.items; track item.page) { <li>{{ i18n.label(item.label, item.labelKey) }}</li> }
                  </ul>
                </div>
              }
            </div>
          }
        </section>
      }
    }
  `,
    styles: [`
    .view { margin-bottom: 1rem; }
    .view-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 1rem; }
    h2 { margin: 0 0 .5rem; font-size: 1.1rem; }
    .tag {
      margin-inline-start: .5rem; padding: .1rem .5rem; border-radius: 999px;
      font-size: .7rem; font-weight: 600; border: 1px solid currentColor; opacity: .7;
    }
    .facts { display: flex; flex-wrap: wrap; gap: .25rem 1.5rem; margin: 0; }
    .facts div { display: flex; gap: .4rem; }
    dt { opacity: .7; }
    dd { margin: 0; font-weight: 600; }
    .layout {
      display: grid; grid-template-columns: repeat(auto-fill, minmax(220px, 1fr));
      gap: 1rem; margin-top: 1rem; padding-top: 1rem; border-top: 1px solid var(--nt-border, rgba(0, 0, 0, .12));
    }
    h3 { margin: 0 0 .35rem; font-size: .9rem; }
    ul { margin: 0; padding-inline-start: 1.1rem; font-size: .85rem; }
    button { width: auto; white-space: nowrap; }
  `]
})
export class MenuViewsComponent implements OnInit {
  readonly i18n = inject(I18nService);
  private readonly api = inject(TenantsApiService);

  readonly views = signal<MenuView[]>([]);
  readonly loading = signal(false);
  readonly error = signal('');
  /** Codes of the views whose layout is expanded. */
  private readonly open = signal<ReadonlySet<string>>(new Set());

  ngOnInit(): void { void this.load(); }

  async load(): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    try {
      this.views.set(await firstValueFrom(this.api.menuViews()));
    } catch (err) {
      this.error.set(err instanceof HttpErrorResponse
        ? (err.error as { title?: string } | null)?.title ?? `Request failed (${err.status}).`
        : 'Unexpected error.');
    } finally {
      this.loading.set(false);
    }
  }

  pageCount(view: MenuView): number {
    return view.groups.reduce((total, group) => total + group.items.length, 0);
  }

  isOpen(code: string): boolean {
    return this.open().has(code);
  }

  toggle(code: string): void {
    const next = new Set(this.open());
    if (!next.delete(code)) { next.add(code); }
    this.open.set(next);
  }
}
