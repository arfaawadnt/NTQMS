import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { DatePipe } from '@angular/common';
import { ObservationAuditsFacade } from './observation-audits.facade';
import { I18nService } from '../../core/i18n.service';
import { PermissionsService } from '../../core/permissions.service';
import { OBSERVATION_AUDIT_STATUSES, ObservationCount } from '../../core/models';
import { PageHeaderComponent } from '../../shared/ui/page-header.component';
import { DrawerComponent } from '../../shared/ui/drawer.component';
import { StatusPillComponent } from '../../shared/ui/status-pill.component';
import { ListStat, ListStatsComponent } from '../../shared/ui/list-stats.component';
import { LoadMoreComponent } from '../../shared/ui/load-more.component';

/** Today's date in the user's own calendar, as <c>yyyy-MM-dd</c>. */
function localToday(): string {
  const now = new Date();
  const two = (n: number) => String(n).padStart(2, '0');
  return `${now.getFullYear()}-${two(now.getMonth() + 1)}-${two(now.getDate())}`;
}

/**
 * Observation audits: pick a tool, read its compliance by unit and month and by
 * criterion, record an audit (opportunities and compliant per criterion), void a
 * wrong one with a reason, and send a period's figures to a quality indicator.
 */
@Component({
    selector: 'qams-observation-audits',
    changeDetection: ChangeDetectionStrategy.OnPush,
    imports: [ReactiveFormsModule, DatePipe, PageHeaderComponent, DrawerComponent, StatusPillComponent, ListStatsComponent, LoadMoreComponent],
    template: `
    <qams-page-header [title]="i18n.t('nav.observationAudits')">
      @if (perms.can('observation-audits.create')) {
        <button (click)="startRecord()">{{ i18n.t('obs.record') }}</button>
      }
      @if (perms.can('indicators.create')) {
        <button class="secondary" (click)="startSend()">{{ i18n.t('obs.toIndicator') }}</button>
      }
    </qams-page-header>

    <div class="filterbar card">
      <select [value]="tool()" (change)="onTool($event)" [attr.aria-label]="i18n.t('obs.tool')">
        @for (t of facade.tools(); track t.code) { <option [value]="t.code">{{ i18n.t('obs.tool.' + t.code) }}</option> }
      </select>
      <select [value]="status()" (change)="onStatus($event)" [attr.aria-label]="i18n.t('obs.status')">
        <option value="">{{ i18n.t('obs.allStatuses') }}</option>
        @for (s of statuses; track s) { <option [value]="s">{{ i18n.t('obs.st.' + s) }}</option> }
      </select>
      <span class="muted">{{ i18n.t('obs.window') }}</span>
    </div>

    <qams-list-stats [stats]="stats()" />
    @if (sent()) { <div class="notice">{{ i18n.t('obs.sent') }}</div> }

    @if (facade.compliance(); as c) {
      <h3>{{ i18n.t('obs.byUnit') }}</h3>
      @if (c.byUnitAndMonth.length === 0) {
        <p class="muted">{{ i18n.t('obs.noAudits') }}</p>
      } @else {
        <div class="card">
          <table>
            <thead><tr>
              <th>{{ i18n.t('obs.unit') }}</th><th>{{ i18n.t('obs.month') }}</th><th class="num">{{ i18n.t('obs.audits') }}</th>
              <th class="num">{{ i18n.t('obs.opportunities') }}</th><th class="num">{{ i18n.t('obs.compliant') }}</th>
              <th class="num">{{ i18n.t('obs.compliance') }}</th>
            </tr></thead>
            <tbody>
              @for (r of c.byUnitAndMonth; track r.unit + r.month) {
                <tr>
                  <td>{{ r.unit }}</td><td>{{ r.month | date:'yyyy-MM' }}</td><td class="num">{{ r.audits }}</td>
                  <td class="num">{{ r.opportunities }}</td><td class="num">{{ r.compliant }}</td>
                  <td class="num strong">{{ percent(r.compliancePercent) }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>

        <h3>{{ i18n.t('obs.byCriterion') }}</h3>
        <div class="card">
          <table>
            <thead><tr>
              <th>{{ i18n.t('obs.criterion') }}</th><th class="num">{{ i18n.t('obs.opportunities') }}</th>
              <th class="num">{{ i18n.t('obs.compliant') }}</th><th class="num">{{ i18n.t('obs.compliance') }}</th>
            </tr></thead>
            <tbody>
              @for (r of c.byCriterion; track r.criterionKey) {
                <tr>
                  <td>{{ criterion(c.toolCode, r.criterionKey) }}</td><td class="num">{{ r.opportunities }}</td>
                  <td class="num">{{ r.compliant }}</td><td class="num strong">{{ percent(r.compliancePercent) }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }
    }

    <h3>{{ i18n.t('obs.auditsHeading') }}</h3>
    @if (facade.loading() && facade.audits().length === 0) {
      <p class="muted">{{ i18n.t('common.loading') }}</p>
    } @else if (facade.audits().length === 0) {
      <p class="muted">{{ i18n.t('obs.noAudits') }}</p>
    } @else {
      <div class="card">
        <table>
          <thead><tr>
            <th>{{ i18n.t('obs.ref') }}</th><th>{{ i18n.t('obs.unit') }}</th><th>{{ i18n.t('obs.observedOn') }}</th>
            <th class="num">{{ i18n.t('obs.opportunities') }}</th><th class="num">{{ i18n.t('obs.compliant') }}</th>
            <th class="num">{{ i18n.t('obs.compliance') }}</th><th>{{ i18n.t('obs.status') }}</th>
          </tr></thead>
          <tbody>
            @for (a of facade.audits(); track a.id) {
              <tr class="clickable" (click)="openDetail(a.id)">
                <td class="code">{{ a.auditRef }}</td><td>{{ a.unit }}</td><td>{{ a.observedOn }}</td>
                <td class="num">{{ a.opportunities }}</td><td class="num">{{ a.compliant }}</td>
                <td class="num">{{ percent(a.compliancePercent) }}</td>
                <td><qams-status-pill [status]="a.status" /></td>
              </tr>
            }
          </tbody>
        </table>
        <qams-load-more [shown]="facade.audits().length" [total]="facade.total()" [hasMore]="facade.hasMore()"
                        [loading]="facade.loading()" (more)="facade.loadMore()" />
      </div>
    }

    <!-- Record an audit -->
    <qams-drawer [open]="showRecord()" [title]="i18n.t('obs.record')" width="640px" (closed)="showRecord.set(false)">
      <form class="drawer-form" [formGroup]="form" (ngSubmit)="save()">
        <div class="grid">
          <div><label>{{ i18n.t('obs.tool') }}</label><input [value]="i18n.t('obs.tool.' + tool())" disabled /></div>
          <div><label>{{ i18n.t('obs.unit') }}</label><input formControlName="unit" [attr.list]="'obs-units'" />
            <datalist id="obs-units">@for (u of units(); track u) { <option [value]="u"></option> }</datalist></div>
          <div><label>{{ i18n.t('obs.observedOn') }}</label><input type="date" formControlName="observedOn" /></div>
        </div>
        <p class="muted">{{ i18n.t('obs.countHint') }}</p>
        <table class="counts">
          <thead><tr><th>{{ i18n.t('obs.criterion') }}</th><th>{{ i18n.t('obs.opportunities') }}</th><th>{{ i18n.t('obs.compliant') }}</th></tr></thead>
          <tbody>
            @for (c of counts(); track c.criterionKey; let i = $index) {
              <tr>
                <td>{{ criterion(tool(), c.criterionKey) }}</td>
                <td><input type="number" min="0" step="1" [value]="c.opportunities" (input)="setCount(i, 'opportunities', $event)" [attr.aria-label]="i18n.t('obs.opportunities')" /></td>
                <td><input type="number" min="0" step="1" [value]="c.compliant" (input)="setCount(i, 'compliant', $event)" [attr.aria-label]="i18n.t('obs.compliant')" /></td>
              </tr>
            }
          </tbody>
        </table>
        @if (!countsValid()) { <div class="error">{{ i18n.t('obs.countError') }}</div> }
        <label>{{ i18n.t('obs.notes') }}</label>
        <textarea rows="2" formControlName="notes"></textarea>
        <div class="row">
          <button type="submit" [disabled]="form.invalid || !countsValid() || facade.loading()">{{ i18n.t('obs.submit') }}</button>
          <button type="button" class="secondary" (click)="showRecord.set(false)">{{ i18n.t('common.cancel') }}</button>
        </div>
        @if (facade.error()) { <div class="error">{{ facade.error() }}</div> }
      </form>
    </qams-drawer>

    <!-- Send a period to an indicator -->
    <qams-drawer [open]="showSend()" [title]="i18n.t('obs.toIndicator')" (closed)="showSend.set(false)">
      <form class="drawer-form" [formGroup]="sendForm" (ngSubmit)="send()">
        <p class="muted">{{ i18n.t('obs.indicatorHint') }}</p>
        <label>{{ i18n.t('obs.indicator') }}</label>
        <select formControlName="indicatorId">
          <option value=""></option>
          @for (ind of facade.indicators(); track ind.id) { <option [value]="ind.id">{{ ind.code }} — {{ ind.name }} ({{ ind.frequency }})</option> }
        </select>
        <div class="grid">
          <div><label>{{ i18n.t('obs.periodDate') }}</label><input type="date" formControlName="period" /></div>
          <div><label>{{ i18n.t('obs.unit') }}</label>
            <select formControlName="unit">
              <option value="">{{ i18n.t('obs.allUnits') }}</option>
              @for (u of units(); track u) { <option [value]="u">{{ u }}</option> }
            </select></div>
        </div>
        <div class="row">
          <button type="submit" [disabled]="sendForm.invalid || facade.loading()">{{ i18n.t('obs.send') }}</button>
          <button type="button" class="secondary" (click)="showSend.set(false)">{{ i18n.t('common.cancel') }}</button>
        </div>
        @if (facade.error()) { <div class="error">{{ facade.error() }}</div> }
      </form>
    </qams-drawer>

    <!-- Audit detail -->
    <qams-drawer [open]="facade.selected() !== null" [title]="facade.selected()?.auditRef ?? ''" width="640px" (closed)="closeDetail()">
      @if (facade.selected(); as a) {
        <dl class="facts">
          <dt>{{ i18n.t('obs.tool') }}</dt><dd>{{ i18n.t('obs.tool.' + a.toolCode) }}</dd>
          <dt>{{ i18n.t('obs.unit') }}</dt><dd>{{ a.unit }}</dd>
          <dt>{{ i18n.t('obs.observedOn') }}</dt><dd>{{ a.observedOn }}</dd>
          <dt>{{ i18n.t('obs.observer') }}</dt><dd>{{ a.observerName ?? '—' }}</dd>
          <dt>{{ i18n.t('obs.compliance') }}</dt><dd class="strong">{{ percent(a.compliancePercent) }} ({{ a.compliant }} / {{ a.opportunities }})</dd>
          <dt>{{ i18n.t('obs.status') }}</dt><dd><qams-status-pill [status]="a.status" /></dd>
          @if (a.notes) { <dt>{{ i18n.t('obs.notes') }}</dt><dd>{{ a.notes }}</dd> }
          @if (a.voidReason) { <dt>{{ i18n.t('obs.voidReason') }}</dt><dd>{{ a.voidReason }}</dd> }
        </dl>
        <table>
          <thead><tr>
            <th>{{ i18n.t('obs.criterion') }}</th><th class="num">{{ i18n.t('obs.opportunities') }}</th>
            <th class="num">{{ i18n.t('obs.compliant') }}</th><th class="num">{{ i18n.t('obs.compliance') }}</th>
          </tr></thead>
          <tbody>
            @for (c of a.counts; track c.criterionKey) {
              <tr>
                <td>{{ criterion(a.toolCode, c.criterionKey) }}</td><td class="num">{{ c.opportunities }}</td>
                <td class="num">{{ c.compliant }}</td><td class="num">{{ ratio(c.compliant, c.opportunities) }}</td>
              </tr>
            }
          </tbody>
        </table>
        @if (a.status === 'Recorded' && perms.can('observation-audits.void')) {
          <form class="drawer-form void" [formGroup]="voidForm" (ngSubmit)="voidAudit(a.id)">
            <p class="muted">{{ i18n.t('obs.voidHint') }}</p>
            <label>{{ i18n.t('obs.voidReason') }}</label>
            <input formControlName="reason" />
            <div class="row"><button type="submit" class="danger" [disabled]="voidForm.invalid || facade.loading()">{{ i18n.t('obs.void') }}</button></div>
            @if (facade.error()) { <div class="error">{{ facade.error() }}</div> }
          </form>
        }
      }
    </qams-drawer>
  `,
    styles: [`
    .filterbar { display: flex; gap: 10px; padding: 10px 14px; margin-bottom: 14px; flex-wrap: wrap; align-items: center; }
    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(160px, 1fr)); gap: .5rem 1rem; }
    .row { display: flex; gap: .6rem; margin-top: 1rem; }
    .clickable { cursor: pointer; }
    h3 { margin: 1.4rem 0 .6rem; }
    .filterbar select, button { width: auto; }
    th.num, td.num { text-align: end; font-variant-numeric: tabular-nums; }
    .strong { font-weight: 600; }
    .counts input { width: 6rem; }
    .counts { margin-bottom: .8rem; }
    .facts { display: grid; grid-template-columns: max-content 1fr; gap: .35rem 1rem; margin: 0 0 1rem; }
    .facts dt { color: var(--nt-muted, #667); }
    .facts dd { margin: 0; }
    .void { margin-top: 1.4rem; border-top: 1px solid var(--nt-border, #dde); padding-top: 1rem; }
    .notice { margin: .6rem 0; padding: .6rem .9rem; border-radius: 6px; background: var(--nt-green-soft, #e7f6ec); }
  `]
})
export class ObservationAuditsComponent implements OnInit {
  readonly facade = inject(ObservationAuditsFacade);
  readonly i18n = inject(I18nService);
  readonly perms = inject(PermissionsService);
  private readonly fb = inject(FormBuilder);

  readonly statuses = OBSERVATION_AUDIT_STATUSES;
  readonly tool = signal('');
  readonly status = signal('');
  readonly showRecord = signal(false);
  readonly showSend = signal(false);
  readonly sent = signal(false);
  readonly counts = signal<ObservationCount[]>([]);

  /** Units already observed with this tool, offered so a unit keeps one spelling. */
  readonly units = computed(() => [...new Set((this.facade.compliance()?.byUnitAndMonth ?? []).map((r) => r.unit))]);

  readonly countsValid = computed(() => {
    const rows = this.counts();
    return rows.every((r) => Number.isInteger(r.opportunities) && Number.isInteger(r.compliant)
        && r.opportunities >= 0 && r.compliant >= 0 && r.compliant <= r.opportunities)
      && rows.some((r) => r.opportunities > 0);
  });

  readonly stats = computed<ListStat[]>(() => {
    const c = this.facade.compliance();
    return [
      { label: this.i18n.t('obs.compliance'), value: this.percent(c?.compliancePercent ?? null), tone: 'green' },
      { label: this.i18n.t('obs.opportunities'), value: c?.opportunities ?? 0, tone: 'blue' },
      { label: this.i18n.t('obs.compliant'), value: c?.compliant ?? 0, tone: 'teal' },
      { label: this.i18n.t('obs.audits'), value: c?.audits ?? 0, tone: 'slate' },
    ];
  });

  readonly form = this.fb.nonNullable.group({
    unit: ['', [Validators.required, Validators.maxLength(100)]],
    observedOn: ['', [Validators.required]],
    notes: ['', [Validators.maxLength(2000)]],
  });

  readonly sendForm = this.fb.nonNullable.group({
    indicatorId: ['', [Validators.required]],
    period: ['', [Validators.required]],
    unit: [''],
  });

  readonly voidForm = this.fb.nonNullable.group({ reason: ['', [Validators.required, Validators.maxLength(1000)]] });

  async ngOnInit(): Promise<void> {
    await this.facade.loadTools();
    const first = this.facade.tools()[0];
    if (first) {
      this.tool.set(first.code);
      await this.facade.open(first.code);
    }
  }

  onTool(event: Event): void {
    this.tool.set((event.target as HTMLSelectElement).value);
    this.sent.set(false);
    void this.facade.open(this.tool(), this.status() || undefined);
  }

  onStatus(event: Event): void {
    this.status.set((event.target as HTMLSelectElement).value);
    void this.facade.open(this.tool(), this.status() || undefined);
  }

  startRecord(): void {
    const criteria = this.facade.tools().find((t) => t.code === this.tool())?.criteria ?? [];
    this.counts.set(criteria.map((criterionKey) => ({ criterionKey, opportunities: 0, compliant: 0 })));
    this.form.reset({ unit: '', observedOn: localToday(), notes: '' });
    this.showRecord.set(true);
  }

  setCount(index: number, field: 'opportunities' | 'compliant', event: Event): void {
    const value = Number((event.target as HTMLInputElement).value);
    this.counts.update((rows) => rows.map((row, i) => (i === index ? { ...row, [field]: value } : row)));
  }

  async save(): Promise<void> {
    if (this.form.invalid || !this.countsValid()) { return; }
    const raw = this.form.getRawValue();
    const id = await this.facade.record({
      toolCode: this.tool(), unit: raw.unit, observedOn: raw.observedOn,
      counts: this.counts().filter((c) => c.opportunities > 0), notes: raw.notes || null, departmentId: null,
    });
    if (id) { this.showRecord.set(false); }
  }

  startSend(): void {
    this.sent.set(false);
    this.sendForm.reset({ indicatorId: '', period: localToday(), unit: '' });
    this.showSend.set(true);
    void this.facade.loadIndicators();
  }

  async send(): Promise<void> {
    if (this.sendForm.invalid) { return; }
    const raw = this.sendForm.getRawValue();
    const done = await this.facade.sendToIndicator(raw.indicatorId, { toolCode: this.tool(), period: raw.period, unit: raw.unit || null });
    if (done) {
      this.showSend.set(false);
      this.sent.set(true);
    }
  }

  openDetail(id: string): void {
    this.voidForm.reset({ reason: '' });
    void this.facade.loadDetail(id);
  }

  closeDetail(): void { this.facade.clearDetail(); }

  async voidAudit(id: string): Promise<void> {
    if (this.voidForm.invalid) { return; }
    await this.facade.void(id, this.voidForm.getRawValue().reason);
  }

  criterion(toolCode: string, key: string): string { return this.i18n.t(`obs.crit.${toolCode}.${key}`); }

  /** A percentage as shown; a dash where nothing was observed. */
  percent(value: number | null): string { return value === null ? '—' : `${value.toFixed(1)} %`; }

  ratio(compliant: number, opportunities: number): string {
    return opportunities === 0 ? '—' : this.percent(Math.round((compliant * 1000) / opportunities) / 10);
  }
}
