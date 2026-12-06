import { ChangeDetectionStrategy, Component, OnChanges, OnInit, computed, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterOutlet } from '@angular/router';
import { RegistersFacade } from './registers.facade';
import { I18nService } from '../../core/i18n.service';
import { OrgDataService } from '../../core/org-data.service';
import { PermissionsService } from '../../core/permissions.service';
import { REGISTER_RECORD_STATUSES } from '../../core/models';
import { PageHeaderComponent } from '../../shared/ui/page-header.component';
import { DrawerComponent } from '../../shared/ui/drawer.component';
import { StatusPillComponent } from '../../shared/ui/status-pill.component';
import { ListStat, ListStatsComponent } from '../../shared/ui/list-stats.component';
import { LoadMoreComponent } from '../../shared/ui/load-more.component';
import { UserSelectComponent } from '../../shared/ui/user-select.component';
import { RegisterFieldsComponent, registerControls, registerValues } from '../../shared/ui/register-fields.component';

/** Longest record title; mirrors RegisterRecord.MaxTitleLength. */
const MAX_TITLE = 300;

/**
 * The page of one register: its records, a filter, and the form that captures
 * a new record. The form is built from the register's own definition, so every
 * register shares this page.
 */
@Component({
    selector: 'qams-register-list',
    changeDetection: ChangeDetectionStrategy.OnPush,
    imports: [
      ReactiveFormsModule, DatePipe, RouterOutlet, PageHeaderComponent, DrawerComponent, StatusPillComponent,
      ListStatsComponent, LoadMoreComponent, UserSelectComponent, RegisterFieldsComponent,
    ],
    template: `
    <qams-page-header [title]="title()" [subtitle]="i18n.t('reg.listSubtitle')">
      @if (facade.definition() && perms.can('registers.create')) {
        <button (click)="openForm()">{{ i18n.t('reg.new') }}</button>
      }
    </qams-page-header>

    <qams-list-stats [stats]="stats()" ratioFromFirst />

    <div class="filterbar card">
      <input [value]="search()" (change)="applySearch($any($event.target).value)"
             [placeholder]="i18n.t('reg.search')" [attr.aria-label]="i18n.t('common.search')" />
      <select [value]="statusFilter()" (change)="applyStatus($any($event.target).value)" [attr.aria-label]="i18n.t('reg.status')">
        <option value="">{{ i18n.t('reg.allStatuses') }}</option>
        @for (s of statuses; track s) { <option [value]="s">{{ i18n.t('reg.status.' + s) }}</option> }
      </select>
    </div>

    <qams-drawer [open]="showForm()" [title]="i18n.t('reg.new')" (closed)="showForm.set(false)">
      <!-- Drawn only while open: the field controls exist once openForm() has built them. -->
      @if (showForm() && facade.definition()) {
        <form class="drawer-form" [formGroup]="form" (ngSubmit)="create()">
          <label for="reg-title">{{ i18n.t('reg.recordTitle') }}</label>
          <input id="reg-title" formControlName="title" />
          @if (facade.definition()?.source; as kind) {
            <label for="reg-source">{{ i18n.t('reg.source.' + kind) }}</label>
            <input (change)="searchSources($any($event.target).value)"
                   [placeholder]="i18n.t('reg.sourceSearch')" [attr.aria-label]="i18n.t('reg.sourceSearch')" />
            <select id="reg-source" formControlName="sourceId">
              <option value="">{{ i18n.t('reg.sourceChoose') }}</option>
              @for (o of facade.sources(); track o.id) { <option [value]="o.id">{{ o.label }}</option> }
            </select>
            @if (!facade.loading() && facade.sources().length === 0) { <p class="muted">{{ i18n.t('reg.sourceNone') }}</p> }
          }
          <qams-register-fields [fields]="fields()" [group]="form.controls.values" />
          <div class="grid">
            <div>
              <label>{{ i18n.t('reg.owner') }} <span class="muted">({{ i18n.t('common.optional') }})</span></label>
              <qams-user-select formControlName="ownerUserId" />
            </div>
            <div>
              <label for="reg-due">{{ i18n.t('reg.dueDate') }} <span class="muted">({{ i18n.t('common.optional') }})</span></label>
              <input id="reg-due" type="date" formControlName="dueDate" />
            </div>
          </div>
          <div class="row">
            <button type="submit" [disabled]="form.invalid || facade.loading()">{{ i18n.t('reg.create') }}</button>
            <button type="button" class="secondary" (click)="showForm.set(false)">{{ i18n.t('common.cancel') }}</button>
          </div>
          @if (facade.error()) { <div class="error">{{ facade.error() }}</div> }
        </form>
      }
    </qams-drawer>

    @if (facade.loading() && facade.list().length === 0) {
      <p class="muted">{{ i18n.t('common.loading') }}</p>
    } @else if (!facade.definition()) {
      <div class="error">{{ facade.error() }}</div>
    } @else if (facade.list().length === 0) {
      <p class="muted">{{ i18n.t('reg.empty') }}</p>
    } @else {
      <div class="card">
        <table>
          <thead><tr>
            <th>{{ i18n.t('reg.ref') }}</th><th>{{ i18n.t('reg.recordTitle') }}</th><th>{{ i18n.t('reg.stage') }}</th>
            <th>{{ i18n.t('reg.status') }}</th><th>{{ i18n.t('reg.owner') }}</th><th>{{ i18n.t('reg.dueDate') }}</th>
          </tr></thead>
          <tbody>
            @for (r of facade.list(); track r.id) {
              <tr class="clickable" (click)="open(r.id)">
                <td><span class="code">{{ r.recordRef }}</span></td>
                <td>{{ r.title }}</td>
                <td>{{ i18n.label(r.stageLabel, null) || r.stageKey }}</td>
                <td><qams-status-pill [status]="r.status" /></td>
                <td>{{ org.userName(r.ownerUserId) || '—' }}</td>
                <td>@if (r.dueDate) { {{ r.dueDate | date:'mediumDate' }} } @else { — }</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <qams-load-more [shown]="facade.list().length" [total]="facade.total()" [hasMore]="facade.hasMore()"
                      [loading]="facade.loading()" (more)="facade.loadMore()" />
    }

    <qams-drawer [open]="detailOpen()" [title]="title()" width="920px" (closed)="closeDetail()">
      <router-outlet (activate)="detailOpen.set(true)" (deactivate)="detailClosed()" />
    </qams-drawer>
  `,
    styles: [`
    .filterbar { display: flex; gap: .6rem; padding: .6rem .8rem; margin-bottom: 1rem; }
    .filterbar input { flex: 1; }
    .grid { display: grid; grid-template-columns: 1fr 1fr; gap: .5rem 1rem; margin-top: .5rem; }
    .row { display: flex; gap: .6rem; margin-top: 1rem; }
    .clickable { cursor: pointer; }
    select, button { width: auto; }
  `]
})
export class RegisterListComponent implements OnInit, OnChanges {
  readonly facade = inject(RegistersFacade);
  readonly i18n = inject(I18nService);
  readonly perms = inject(PermissionsService);
  readonly org = inject(OrgDataService);
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);

  /** The register's code, from the route. */
  readonly code = input.required<string>();

  /**
   * From the query string: the record a new record is to be raised against. A
   * source page links here with it, and the form opens with that source chosen.
   */
  readonly source = input<string>();

  readonly statuses = REGISTER_RECORD_STATUSES;
  readonly showForm = signal(false);
  readonly detailOpen = signal(false);
  readonly statusFilter = signal('');
  readonly search = signal('');

  readonly title = computed(() => {
    const definition = this.facade.definition();
    return definition ? this.i18n.label(definition.name, null) : this.i18n.t('reg.title');
  });

  readonly fields = computed(() => this.facade.definition()?.fields ?? []);

  readonly stats = computed<ListStat[]>(() => {
    const summary = this.facade.registers().find((r) => r.code === this.code());
    return [
      { label: this.i18n.t('stat.total'), value: summary?.totalRecords ?? 0, tone: 'slate' },
      { label: this.i18n.t('stat.open'), value: summary?.openRecords ?? 0, tone: 'blue' },
    ];
  });

  readonly form = this.fb.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(MAX_TITLE)]],
    ownerUserId: [''],
    dueDate: [''],
    sourceId: [''],
    values: this.fb.nonNullable.record<string>({}),
  });

  ngOnInit(): void {
    void this.org.ensureDirectory();
  }

  /** The route reuses this page when the user moves from one register to another. */
  ngOnChanges(): void {
    this.statusFilter.set('');
    this.search.set('');
    this.showForm.set(false);
    void this.reload().then(() => this.openForSource());
  }

  applyStatus(status: string): void {
    this.statusFilter.set(status);
    void this.reload();
  }

  applySearch(term: string): void {
    this.search.set(term.trim());
    void this.reload();
  }

  /** Builds the form from the register's fields and opens it empty. */
  openForm(): void {
    const definition = this.facade.definition();
    if (!definition) { return; }
    this.form.setControl('values', registerControls(this.fb, definition.fields));
    this.form.controls.sourceId.setValidators(definition.source ? [Validators.required] : []);
    this.form.reset();
    this.showForm.set(true);
    if (definition.source) { void this.facade.loadSources(this.code()); }
  }

  searchSources(term: string): void {
    this.form.controls.sourceId.setValue('');
    void this.facade.loadSources(this.code(), term.trim() || undefined);
  }

  /** Opens the form with the source named in the query string already chosen. */
  private async openForSource(): Promise<void> {
    const source = this.source();
    const definition = this.facade.definition();
    if (!source || !definition?.source || !this.perms.can('registers.create')) { return; }
    this.form.setControl('values', registerControls(this.fb, definition.fields));
    this.form.controls.sourceId.setValidators([Validators.required]);
    this.form.reset();
    await this.facade.loadSources(this.code(), undefined, source);
    if (this.facade.sources().some((o) => o.id === source)) { this.form.controls.sourceId.setValue(source); }
    this.showForm.set(true);
  }

  async create(): Promise<void> {
    if (this.form.invalid) { return; }
    const raw = this.form.getRawValue();
    const id = await this.facade.create(this.code(), {
      title: raw.title,
      values: registerValues(this.form.controls.values),
      ownerUserId: raw.ownerUserId || null,
      dueDate: raw.dueDate || null,
      sourceId: raw.sourceId || null,
    });
    if (id) {
      this.showForm.set(false);
      await this.reload();
      void this.router.navigate(['/registers', this.code(), id]);
    }
  }

  open(id: string): void { void this.router.navigate(['/registers', this.code(), id]); }
  closeDetail(): void { void this.router.navigate(['/registers', this.code()]); }

  /** A record may have moved stage or closed while its workspace was open. */
  detailClosed(): void {
    this.detailOpen.set(false);
    void this.reload();
  }

  private async reload(): Promise<void> {
    await this.facade.openRegister(this.code(), this.statusFilter() || undefined, this.search() || undefined);
    await this.facade.loadRegisters();
  }
}
