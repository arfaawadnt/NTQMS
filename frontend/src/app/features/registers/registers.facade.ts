import { Injectable, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { Observable, firstValueFrom } from 'rxjs';
import { FilesApiService } from '../../core/api/files-api.service';
import { RegistersApiService } from '../../core/api/registers-api.service';
import {
  RegisterDefinition, RegisterRecordDetail, RegisterRecordListItem, RegisterSourceOption, RegisterSummary,
  SaveRegisterRecordRequest,
} from '../../core/models';

/**
 * Signal-based facade for the register engine. Owns the list of shipped
 * registers, the register currently open (its definition and a page of its
 * records) and the loaded record, refreshing the record after each write.
 */
@Injectable({ providedIn: 'root' })
export class RegistersFacade {
  private readonly api = inject(RegistersApiService);
  private readonly files = inject(FilesApiService);

  private readonly _registers = signal<RegisterSummary[]>([]);
  private readonly _definition = signal<RegisterDefinition | null>(null);
  private readonly _list = signal<RegisterRecordListItem[]>([]);
  private readonly _selected = signal<RegisterRecordDetail | null>(null);
  private readonly _sources = signal<RegisterSourceOption[]>([]);
  private readonly _page = signal(1);
  private readonly _total = signal(0);
  private readonly _hasMore = signal(false);
  private readonly _loading = signal(false);
  private readonly _error = signal('');

  readonly registers = this._registers.asReadonly();
  readonly definition = this._definition.asReadonly();
  readonly list = this._list.asReadonly();
  readonly selected = this._selected.asReadonly();
  /** What a new record of the open register can be raised against. */
  readonly sources = this._sources.asReadonly();
  readonly total = this._total.asReadonly();
  readonly hasMore = this._hasMore.asReadonly();
  readonly loading = this._loading.asReadonly();
  readonly error = this._error.asReadonly();

  private lastCode = '';
  private lastStatus?: string;
  private lastSearch?: string;

  async loadRegisters(): Promise<void> {
    await this.run(async () => this._registers.set(await firstValueFrom(this.api.list())));
  }

  /** Opens a register: its definition and the first page of its records. */
  async openRegister(code: string, status?: string, search?: string): Promise<void> {
    if (code !== this.lastCode) {
      this._definition.set(null);
      this._list.set([]);
      this._total.set(0);
    }

    this.lastCode = code;
    this.lastStatus = status;
    this.lastSearch = search;
    await this.run(async () => {
      this._definition.set(await firstValueFrom(this.api.definition(code)));
      const page = await firstValueFrom(this.api.recordsOf(code, status, search));
      this._page.set(1);
      this._list.set(page.items);
      this._total.set(page.total);
      this._hasMore.set(page.hasMore);
    });
  }

  async loadMore(): Promise<void> {
    if (this._loading() || !this._hasMore()) { return; }
    await this.run(async () => {
      const next = this._page() + 1;
      const page = await firstValueFrom(this.api.recordsOf(this.lastCode, this.lastStatus, this.lastSearch, next));
      this._page.set(next);
      this._list.update((items) => [...items, ...page.items]);
      this._total.set(page.total);
      this._hasMore.set(page.hasMore);
    });
  }

  /** Loads the records a new record can be raised against, narrowed by a search term or to one id. */
  async loadSources(code: string, search?: string, id?: string): Promise<void> {
    this._sources.set([]);
    await this.run(async () => this._sources.set(await firstValueFrom(this.api.sources(code, search, id))));
  }

  async loadRecord(id: string): Promise<void> {
    this._selected.set(null);
    await this.run(async () => this._selected.set(await firstValueFrom(this.api.getById(id))));
  }

  async create(code: string, request: SaveRegisterRecordRequest): Promise<string | null> {
    return this.run(async () => (await firstValueFrom(this.api.create(code, request))).id);
  }

  /** Saves an edit; resolves true when the server accepted it. */
  async update(id: string, request: SaveRegisterRecordRequest): Promise<boolean> {
    await this.mutate(id, () => this.api.update(id, request));
    return this._error() === '';
  }

  async advance(id: string): Promise<void> { await this.mutate(id, () => this.api.advance(id, null)); }
  async sendBack(id: string, comment: string): Promise<void> { await this.mutate(id, () => this.api.sendBack(id, comment)); }
  async close(id: string): Promise<void> { await this.mutate(id, () => this.api.close(id, null)); }
  async voidRecord(id: string, reason: string): Promise<void> { await this.mutate(id, () => this.api.void(id, reason)); }

  /** Uploads the file to the object store, then attaches it to the record as evidence. */
  async attachEvidence(id: string, file: File): Promise<void> {
    await this.run(async () => {
      const stored = await firstValueFrom(this.files.upload(file));
      await firstValueFrom(this.api.attachEvidence(id, stored.id));
      this._selected.set(await firstValueFrom(this.api.getById(id)));
    });
  }

  async removeEvidence(id: string, evidenceId: string): Promise<void> { await this.mutate(id, () => this.api.removeEvidence(id, evidenceId)); }
  async downloadEvidence(fileId: string, fileName: string): Promise<void> { await this.run(() => this.files.download(fileId, fileName)); }
  async linkNonconformance(id: string, ncRef: string): Promise<void> { await this.mutate(id, () => this.api.linkNonconformance(id, ncRef)); }
  async unlinkNonconformance(id: string): Promise<void> { await this.mutate(id, () => this.api.unlinkNonconformance(id)); }

  private async mutate(id: string, call: () => Observable<void>): Promise<void> {
    await this.run(async () => {
      await firstValueFrom(call());
      this._selected.set(await firstValueFrom(this.api.getById(id)));
    });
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
