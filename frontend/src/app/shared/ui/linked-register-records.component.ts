import { ChangeDetectionStrategy, Component, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { RegistersApiService } from '../../core/api/registers-api.service';
import { I18nService } from '../../core/i18n.service';
import { PermissionsService } from '../../core/permissions.service';
import { LinkedRegisterRecord, RegisterSourceKind } from '../../core/models';
import { StatusPillComponent } from './status-pill.component';

/**
 * The register records raised against the record a page shows: an instrument's
 * out-of-tolerance impact assessments, a QC profile's exceptions, and so on.
 * Drawn only for a user who may see registers. With a source id it also offers
 * to raise a new record against that source.
 */
@Component({
    selector: 'qams-linked-register-records',
    changeDetection: ChangeDetectionStrategy.OnPush,
    imports: [RouterLink, StatusPillComponent],
    template: `
    @if (perms.can('registers.view')) {
      <section class="card">
        <div class="head">
          <h3>{{ i18n.t(titleKey()) }}</h3>
          @if (sourceId() && perms.can('registers.create')) {
            <a [routerLink]="['/registers', register()]" [queryParams]="{ source: sourceId() }">{{ i18n.t('reg.raise') }}</a>
          }
        </div>
        @if (failed()) {
          <div class="error">{{ i18n.t('reg.linkedFailed') }}</div>
        } @else if (records().length === 0) {
          <p class="muted">{{ i18n.t('reg.linkedNone') }}</p>
        } @else {
          <table>
            <thead><tr>
              <th>{{ i18n.t('reg.ref') }}</th><th>{{ i18n.t('reg.recordTitle') }}</th>
              @if (parentId()) { <th>{{ i18n.t('reg.source.' + kind()) }}</th> }
              <th>{{ i18n.t('reg.stage') }}</th><th>{{ i18n.t('reg.status') }}</th>
            </tr></thead>
            <tbody>
              @for (r of records(); track r.id) {
                <tr>
                  <td><a class="code" [routerLink]="['/registers', r.registerCode, r.id]">{{ r.recordRef }}</a></td>
                  <td>{{ r.title }}</td>
                  @if (parentId()) { <td>{{ r.sourceRef }}</td> }
                  <td>{{ i18n.label(r.stageLabel, null) || '—' }}</td>
                  <td><qams-status-pill [status]="r.status" /></td>
                </tr>
              }
            </tbody>
          </table>
        }
      </section>
    }
  `,
    styles: [`
    .card { margin-bottom: 1rem; }
    .head { display: flex; justify-content: space-between; align-items: baseline; gap: 1rem; }
  `]
})
export class LinkedRegisterRecordsComponent {
  readonly i18n = inject(I18nService);
  readonly perms = inject(PermissionsService);
  private readonly api = inject(RegistersApiService);

  /** The kind of record the page shows. */
  readonly kind = input.required<RegisterSourceKind>();
  /** The register whose records are raised against that kind. */
  readonly register = input.required<string>();
  /** Translation key of the card's heading (the register's name). */
  readonly titleKey = input.required<string>();
  /** The record the page shows. */
  readonly sourceId = input<string>();
  /** For QC runs: the QC profile whose runs are meant, instead of one run. */
  readonly parentId = input<string>();

  readonly records = signal<LinkedRegisterRecord[]>([]);
  readonly failed = signal(false);

  constructor() {
    effect(() => {
      const kind = this.kind();
      const sourceId = this.sourceId();
      const parentId = this.parentId();
      if (this.perms.can('registers.view') && (sourceId || parentId)) {
        void this.load(kind, sourceId, parentId);
      }
    });
  }

  private async load(kind: RegisterSourceKind, sourceId?: string, parentId?: string): Promise<void> {
    this.failed.set(false);
    try {
      this.records.set(await firstValueFrom(this.api.bySource(kind, sourceId, parentId)));
    } catch {
      this.records.set([]);
      this.failed.set(true);
    }
  }
}
