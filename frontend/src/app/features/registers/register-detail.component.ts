import { ChangeDetectionStrategy, Component, OnChanges, OnInit, computed, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { RegistersFacade } from './registers.facade';
import { I18nService } from '../../core/i18n.service';
import { OrgDataService } from '../../core/org-data.service';
import { PermissionsService } from '../../core/permissions.service';
import { TextPromptService } from '../../core/text-prompt.service';
import { RegisterField, RegisterRecordDetail, RegisterSourceKind } from '../../core/models';
import { PageHeaderComponent } from '../../shared/ui/page-header.component';
import { StatusPillComponent } from '../../shared/ui/status-pill.component';
import { UserSelectComponent } from '../../shared/ui/user-select.component';
import { RegisterFieldsComponent, registerControls, registerValues } from '../../shared/ui/register-fields.component';

/** Longest record title; mirrors RegisterRecord.MaxTitleLength. */
const MAX_TITLE = 300;

/** Where the page of a source record lives. A QC run has no page of its own. */
const SOURCE_PAGES: Partial<Record<RegisterSourceKind, string>> = {
  Equipment: '/equipment',
  PtPlan: '/pt-plans',
  ReferenceStandard: '/reference-standards',
};

/**
 * The workspace of one register record: its values under the names its own
 * definition version gives them, where it stands in the register's stages, the
 * moves it may make next, and the history of the moves it has made.
 */
@Component({
    selector: 'qams-register-detail',
    changeDetection: ChangeDetectionStrategy.OnPush,
    imports: [ReactiveFormsModule, DatePipe, RouterLink, PageHeaderComponent, StatusPillComponent, UserSelectComponent, RegisterFieldsComponent],
    template: `
    @if (facade.selected(); as r) {
      <qams-page-header [title]="r.recordRef + ' — ' + r.title" [subtitle]="i18n.label(r.definition.name, null)">
        @if (r.definition.confidential) { <span class="pill">{{ i18n.t('reg.confidential') }}</span> }
      </qams-page-header>

      <ol class="stages" [attr.aria-label]="i18n.t('reg.stage')">
        @for (s of r.definition.stages; track s.key; let i = $index) {
          <li [class.done]="i < stageIndex()" [class.current]="i === stageIndex()">{{ i18n.label(s.label, null) }}</li>
        }
      </ol>

      <div class="meta">
        <div><span class="muted">{{ i18n.t('reg.status') }}</span> <qams-status-pill [status]="r.status" /></div>
        <div><span class="muted">{{ i18n.t('reg.owner') }}</span> {{ org.userName(r.ownerUserId) || '—' }}</div>
        <div><span class="muted">{{ i18n.t('reg.dueDate') }}</span> @if (r.dueDate) { {{ r.dueDate | date:'mediumDate' }} } @else { — }</div>
        <div><span class="muted">{{ i18n.t('reg.createdBy') }}</span> {{ r.createdBy || '—' }} · {{ r.createdAtUtc | date:'medium' }}</div>
        @if (r.sourceKind) {
          <div>
            <span class="muted">{{ i18n.t('reg.source.' + r.sourceKind) }}</span>
            @if (sourcePage(r); as page) { <a [routerLink]="page">{{ r.sourceRef }}</a> } @else { {{ r.sourceRef }} }
          </div>
        }
      </div>

      @if (r.status === 'Open') {
        <div class="actions">
          @if (perms.can('registers.edit')) {
            @if (!editing()) { <button class="secondary" (click)="startEdit(r)">{{ i18n.t('reg.edit') }}</button> }
            @if (canAdvance()) { <button (click)="facade.advance(r.id)" [disabled]="facade.loading()">{{ i18n.t('reg.advance') }}</button> }
            @if (canSendBack()) { <button class="secondary" (click)="sendBack(r.id)" [disabled]="facade.loading()">{{ i18n.t('reg.sendBack') }}</button> }
          }
          @if (canClose()) {
            @if (perms.can('registers.approve')) {
              <button (click)="facade.close(r.id)" [disabled]="facade.loading()">{{ i18n.t('reg.close') }}</button>
            } @else {
              <span class="muted">{{ i18n.t('reg.closeNeedsApprover') }}</span>
            }
          }
          @if (perms.can('registers.void')) {
            <button class="danger" (click)="voidRecord(r.id)" [disabled]="facade.loading()">{{ i18n.t('reg.void') }}</button>
          }
        </div>
      } @else if (r.status === 'Closed') {
        <p class="muted">{{ i18n.t('reg.closedNote') }}</p>
      } @else {
        <p class="muted">{{ i18n.t('reg.voidedNote') }} {{ r.voidReason }}</p>
      }
      @if (facade.error()) { <div class="error">{{ facade.error() }}</div> }

      @if (editing()) {
        <form class="card edit" [formGroup]="form" (ngSubmit)="save(r.id)">
          <label for="reg-edit-title">{{ i18n.t('reg.recordTitle') }}</label>
          <input id="reg-edit-title" formControlName="title" />
          <qams-register-fields [fields]="r.definition.fields" [group]="form.controls.values" />
          <div class="grid">
            <div>
              <label>{{ i18n.t('reg.owner') }} <span class="muted">({{ i18n.t('common.optional') }})</span></label>
              <qams-user-select formControlName="ownerUserId" />
            </div>
            <div>
              <label for="reg-edit-due">{{ i18n.t('reg.dueDate') }} <span class="muted">({{ i18n.t('common.optional') }})</span></label>
              <input id="reg-edit-due" type="date" formControlName="dueDate" />
            </div>
          </div>
          <div class="row">
            <button type="submit" [disabled]="form.invalid || facade.loading()">{{ i18n.t('common.save') }}</button>
            <button type="button" class="secondary" (click)="editing.set(false)">{{ i18n.t('common.cancel') }}</button>
          </div>
        </form>
      } @else {
        <section class="card">
          <h3>{{ i18n.t('reg.details') }}</h3>
          <dl>
            @for (f of r.definition.fields; track f.key) {
              <dt>{{ i18n.label(f.label, null) }}</dt>
              <dd [class.long]="f.type === 'LongText'">{{ display(f, r.values[f.key]) }}</dd>
            }
          </dl>
        </section>
      }

      <section class="card">
        <h3>{{ i18n.t('reg.evidence') }}</h3>
        @if (r.evidence.length === 0) { <p class="muted">{{ i18n.t('reg.noEvidence') }}</p> }
        @for (e of r.evidence; track e.id) {
          <div class="row-item">
            <span>{{ e.fileName }}<br><span class="muted small">{{ org.userName(e.addedByUserId) || '—' }} · {{ e.addedAtUtc | date:'medium' }}</span></span>
            <span class="row-actions">
              <button class="link" (click)="facade.downloadEvidence(e.fileId, e.fileName)">{{ i18n.t('reg.download') }}</button>
              @if (r.status === 'Open' && perms.can('registers.edit')) {
                <button class="link danger-link" (click)="facade.removeEvidence(r.id, e.id)">{{ i18n.t('reg.remove') }}</button>
              }
            </span>
          </div>
        }
        @if (r.status === 'Open' && perms.can('registers.edit')) {
          <label class="attach">
            <span class="muted">{{ facade.loading() ? i18n.t('reg.attaching') : i18n.t('reg.attach') }}</span>
            <input type="file" [disabled]="facade.loading()" (change)="attach(r.id, $event)" [attr.aria-label]="i18n.t('reg.attach')" />
          </label>
        }
      </section>

      <section class="card">
        <h3>{{ i18n.t('reg.nc') }}</h3>
        @if (r.linkedNcRef) {
          <div class="row-item">
            <span class="code">{{ r.linkedNcRef }}</span>
            @if (r.status === 'Open' && perms.can('registers.edit')) {
              <button class="link danger-link" (click)="facade.unlinkNonconformance(r.id)">{{ i18n.t('reg.unlink') }}</button>
            }
          </div>
        } @else {
          <p class="muted">{{ i18n.t('reg.noNc') }}</p>
          @if (r.status === 'Open' && perms.can('registers.edit')) {
            <div class="inline">
              <input [value]="ncRef()" (input)="ncRef.set($any($event.target).value)"
                     [placeholder]="i18n.t('reg.ncRef')" [attr.aria-label]="i18n.t('reg.ncRef')" />
              <button type="button" [disabled]="!ncRef().trim() || facade.loading()" (click)="link(r.id)">{{ i18n.t('reg.link') }}</button>
            </div>
          }
        }
      </section>

      <section class="card">
        <h3>{{ i18n.t('reg.history') }}</h3>
        @if (r.history.length === 0) { <p class="muted">{{ i18n.t('reg.noHistory') }}</p> }
        @for (h of r.history; track $index) {
          <div class="row-item">
            <span>
              {{ stageName(r, h.fromStage) }} → {{ stageName(r, h.toStage) }}
              @if (h.comment) { <br><span class="muted">{{ h.comment }}</span> }
            </span>
            <span class="muted small">{{ org.userName(h.byUserId) || '—' }} · {{ h.atUtc | date:'medium' }}</span>
          </div>
        }
      </section>
    } @else if (facade.error()) {
      <div class="error">{{ facade.error() }}</div>
    } @else {
      <p class="muted">{{ i18n.t('common.loading') }}</p>
    }
  `,
    styles: [`
    .stages { display: flex; flex-wrap: wrap; gap: .4rem; list-style: none; padding: 0; margin: 0 0 1rem; }
    .stages li {
      padding: .25rem .7rem; border: 1px solid var(--nt-border); border-radius: 999px;
      font-size: 12px; color: var(--nt-ink-neutral);
    }
    .stages li.done { border-color: var(--nt-teal); color: var(--nt-ink-teal); }
    .stages li.current { border-color: var(--nt-blue); color: var(--nt-ink-info); font-weight: 700; }
    .meta { display: flex; flex-wrap: wrap; gap: .4rem 1.5rem; margin-bottom: 1rem; }
    .actions { display: flex; flex-wrap: wrap; gap: .6rem; align-items: center; margin-bottom: 1rem; }
    .card { margin-bottom: 1rem; }
    dl { display: grid; grid-template-columns: minmax(160px, 1fr) 2fr; gap: .4rem 1rem; margin: 0; }
    dt { color: var(--nt-ink-neutral); }
    dd { margin: 0; }
    dd.long { white-space: pre-wrap; }
    .grid { display: grid; grid-template-columns: 1fr 1fr; gap: .5rem 1rem; margin-top: .5rem; }
    .row { display: flex; gap: .6rem; margin-top: 1rem; }
    .row-item { display: flex; justify-content: space-between; gap: 1rem; padding: .4rem 0; border-bottom: 1px solid var(--nt-border); }
    .small { font-size: 12px; text-align: end; }
    .row-actions { display: flex; gap: .8rem; align-items: center; }
    .attach { display: flex; flex-direction: column; gap: .3rem; margin-top: .6rem; }
    .inline { display: flex; gap: .6rem; }
    .inline input { flex: 1; }
    button { width: auto; }
  `]
})
export class RegisterDetailComponent implements OnInit, OnChanges {
  readonly facade = inject(RegistersFacade);
  readonly i18n = inject(I18nService);
  readonly perms = inject(PermissionsService);
  readonly org = inject(OrgDataService);
  private readonly fb = inject(FormBuilder);
  private readonly prompts = inject(TextPromptService);

  readonly id = input.required<string>();
  readonly editing = signal(false);

  /** The route of the record this one was raised against, when that kind of record has a page. */
  sourcePage(r: RegisterRecordDetail): string[] | null {
    const base = r.sourceKind ? SOURCE_PAGES[r.sourceKind] : undefined;
    return base && r.sourceId ? [base, r.sourceId] : null;
  }
  readonly ncRef = signal('');

  readonly stageIndex = computed(() => {
    const record = this.facade.selected();
    return record ? record.definition.stages.findIndex((s) => s.key === record.stageKey) : -1;
  });

  private readonly stageCount = computed(() => this.facade.selected()?.definition.stages.length ?? 0);

  /** The next stage is not the last one, so the record can simply move on. */
  readonly canAdvance = computed(() => this.stageIndex() >= 0 && this.stageIndex() < this.stageCount() - 2);
  /** The next stage is the last one: moving there closes the record. */
  readonly canClose = computed(() => this.stageIndex() === this.stageCount() - 2);
  readonly canSendBack = computed(() => this.stageIndex() > 0);

  readonly form = this.fb.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(MAX_TITLE)]],
    ownerUserId: [''],
    dueDate: [''],
    values: this.fb.nonNullable.record<string>({}),
  });

  ngOnInit(): void {
    void this.org.ensureDirectory();
  }

  ngOnChanges(): void {
    this.editing.set(false);
    void this.facade.loadRecord(this.id());
  }

  /** A stored value as a reader sees it: the choice's name, yes / no, or the text itself. */
  display(field: RegisterField, value: string | undefined): string {
    if (value === undefined || value === '') { return '—'; }
    if (field.type === 'Choice') {
      const choice = field.choices.find((c) => c.value === value);
      return choice ? this.i18n.label(choice.label, null) : value;
    }

    if (field.type === 'YesNo') { return this.i18n.t(value === 'true' ? 'common.yes' : 'common.no'); }
    return value;
  }

  stageName(record: RegisterRecordDetail, key: string): string {
    const stage = record.definition.stages.find((s) => s.key === key);
    return stage ? this.i18n.label(stage.label, null) : key;
  }

  startEdit(record: RegisterRecordDetail): void {
    this.form.setControl('values', registerControls(this.fb, record.definition.fields, record.values));
    this.form.patchValue({ title: record.title, ownerUserId: record.ownerUserId ?? '', dueDate: record.dueDate ?? '' });
    this.editing.set(true);
  }

  async save(id: string): Promise<void> {
    if (this.form.invalid) { return; }
    const raw = this.form.getRawValue();
    const saved = await this.facade.update(id, {
      title: raw.title,
      values: registerValues(this.form.controls.values),
      ownerUserId: raw.ownerUserId || null,
      dueDate: raw.dueDate || null,
    });
    if (saved) { this.editing.set(false); }
  }

  /** Uploads the chosen file and attaches it; the input is cleared so the same file can be chosen again. */
  async attach(id: string, event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) { return; }
    await this.facade.attachEvidence(id, file);
    input.value = '';
  }

  async link(id: string): Promise<void> {
    await this.facade.linkNonconformance(id, this.ncRef().trim());
    if (!this.facade.error()) { this.ncRef.set(''); }
  }

  async sendBack(id: string): Promise<void> {
    const comment = await this.prompts.request({ titleKey: 'reg.sendBack', labelKey: 'reg.sendBackReason' });
    if (comment?.trim()) { await this.facade.sendBack(id, comment.trim()); }
  }

  async voidRecord(id: string): Promise<void> {
    const reason = await this.prompts.request({ titleKey: 'reg.void', labelKey: 'reg.voidReason' });
    if (reason?.trim()) { await this.facade.voidRecord(id, reason.trim()); }
  }
}
