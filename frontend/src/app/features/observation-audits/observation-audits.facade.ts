import { Injectable, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { ObservationAuditsApiService } from '../../core/api/observation-audits-api.service';
import { IndicatorsApiService } from '../../core/api/indicators-api.service';
import {
  IndicatorListItem, ObservationAuditDetail, ObservationAuditListItem, ObservationCompliance, ObservationTool,
  RecordMeasurementFromObservationsRequest, RecordObservationAuditRequest,
} from '../../core/models';

/**
 * Signal-based facade for observation audits. Holds the shipped tools, the open
 * tool's compliance figures and audit list, and the audit being read; every write
 * reloads the figures so the screen never shows a stale percentage.
 */
@Injectable({ providedIn: 'root' })
export class ObservationAuditsFacade {
  private readonly api = inject(ObservationAuditsApiService);
  private readonly indicatorsApi = inject(IndicatorsApiService);

  private readonly _tools = signal<ObservationTool[]>([]);
  private readonly _compliance = signal<ObservationCompliance | null>(null);
  private readonly _audits = signal<ObservationAuditListItem[]>([]);
  private readonly _total = signal(0);
  private readonly _hasMore = signal(false);
  private readonly _page = signal(1);
  private readonly _selected = signal<ObservationAuditDetail | null>(null);
  private readonly _indicators = signal<IndicatorListItem[]>([]);
  private readonly _loading = signal(false);
  private readonly _error = signal('');

  readonly tools = this._tools.asReadonly();
  readonly compliance = this._compliance.asReadonly();
  readonly audits = this._audits.asReadonly();
  readonly total = this._total.asReadonly();
  readonly hasMore = this._hasMore.asReadonly();
  readonly selected = this._selected.asReadonly();
  readonly indicators = this._indicators.asReadonly();
  readonly loading = this._loading.asReadonly();
  readonly error = this._error.asReadonly();

  private toolCode = '';
  private status?: string;

  async loadTools(): Promise<void> {
    await this.run(async () => this._tools.set(await firstValueFrom(this.api.tools())));
  }

  /** Opens a tool: its compliance figures and the first page of its audits. */
  async open(toolCode: string, status?: string): Promise<void> {
    this.toolCode = toolCode;
    this.status = status;
    await this.run(async () => {
      this._compliance.set(await firstValueFrom(this.api.compliance(toolCode)));
      const page = await firstValueFrom(this.api.list(toolCode, status));
      this._page.set(1);
      this._audits.set(page.items);
      this._total.set(page.total);
      this._hasMore.set(page.hasMore);
    });
  }

  async loadMore(): Promise<void> {
    if (this._loading() || !this._hasMore()) { return; }
    await this.run(async () => {
      const next = this._page() + 1;
      const page = await firstValueFrom(this.api.list(this.toolCode, this.status, next));
      this._page.set(next);
      this._audits.update((items) => [...items, ...page.items]);
      this._total.set(page.total);
      this._hasMore.set(page.hasMore);
    });
  }

  async loadDetail(id: string): Promise<void> {
    await this.run(async () => this._selected.set(await firstValueFrom(this.api.get(id))));
  }

  clearDetail(): void { this._selected.set(null); }

  async record(request: RecordObservationAuditRequest): Promise<string | null> {
    const id = await this.run(async () => (await firstValueFrom(this.api.record(request))).id);
    if (id) { await this.open(request.toolCode, this.status); }
    return id;
  }

  async void(id: string, reason: string): Promise<boolean> {
    const done = await this.run(async () => {
      await firstValueFrom(this.api.void(id, reason));
      this._selected.set(await firstValueFrom(this.api.get(id)));
      return true;
    });
    if (done) { await this.open(this.toolCode, this.status); }
    return done === true;
  }

  async loadIndicators(): Promise<void> {
    await this.run(async () => this._indicators.set((await firstValueFrom(this.indicatorsApi.list('Active'))).items));
  }

  /** Records the period's figures on an indicator; false when the server refused. */
  async sendToIndicator(indicatorId: string, request: RecordMeasurementFromObservationsRequest): Promise<boolean> {
    const done = await this.run(async () => {
      await firstValueFrom(this.indicatorsApi.recordMeasurementFromObservations(indicatorId, request));
      return true;
    });
    return done === true;
  }

  private async run<T>(operation: () => Promise<T>): Promise<T | null> {
    this._loading.set(true);
    this._error.set('');
    try {
      return await operation();
    } catch (err) {
      this._error.set(this.describe(err));
      return null;
    } finally {
      this._loading.set(false);
    }
  }

  private describe(err: unknown): string {
    if (err instanceof HttpErrorResponse) {
      return (err.error as { title?: string } | null)?.title ?? `Request failed (${err.status}).`;
    }
    return 'Unexpected error.';
  }
}
