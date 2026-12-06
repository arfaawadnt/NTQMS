import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  CreatedResource, DEFAULT_PAGE_SIZE, LinkedRegisterRecord, Paged, RegisterDefinition, RegisterRecordDetail,
  RegisterRecordListItem, RegisterSourceKind, RegisterSourceOption, RegisterSummary, SaveRegisterRecordRequest,
} from '../models';

/** Typed client for the register engine: the shipped registers and their records. */
@Injectable({ providedIn: 'root' })
export class RegistersApiService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiBaseUrl}/registers`;
  private readonly records = `${environment.apiBaseUrl}/register-records`;

  list(): Observable<RegisterSummary[]> {
    return this.http.get<RegisterSummary[]>(this.base);
  }

  definition(code: string): Observable<RegisterDefinition> {
    return this.http.get<RegisterDefinition>(`${this.base}/${code}`);
  }

  recordsOf(
    code: string, status?: string, search?: string, page = 1, pageSize = DEFAULT_PAGE_SIZE,
  ): Observable<Paged<RegisterRecordListItem>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (status) { params = params.set('status', status); }
    if (search) { params = params.set('search', search); }
    return this.http.get<Paged<RegisterRecordListItem>>(`${this.base}/${code}/records`, { params });
  }

  /** What a new record of the register can be raised against, narrowed by a search term or to one id. */
  sources(code: string, search?: string, id?: string): Observable<RegisterSourceOption[]> {
    let params = new HttpParams();
    if (search) { params = params.set('search', search); }
    if (id) { params = params.set('id', id); }
    return this.http.get<RegisterSourceOption[]>(`${this.base}/${code}/sources`, { params });
  }

  /** The records raised against one source record, or — for QC runs — against the runs of one QC profile. */
  bySource(kind: RegisterSourceKind, sourceId?: string, parentId?: string): Observable<LinkedRegisterRecord[]> {
    let params = new HttpParams().set('kind', kind);
    if (sourceId) { params = params.set('sourceId', sourceId); }
    if (parentId) { params = params.set('parentId', parentId); }
    return this.http.get<LinkedRegisterRecord[]>(`${this.records}/by-source`, { params });
  }

  create(code: string, request: SaveRegisterRecordRequest): Observable<CreatedResource> {
    return this.http.post<CreatedResource>(`${this.base}/${code}/records`, request);
  }

  getById(id: string): Observable<RegisterRecordDetail> {
    return this.http.get<RegisterRecordDetail>(`${this.records}/${id}`);
  }

  update(id: string, request: SaveRegisterRecordRequest): Observable<void> {
    return this.http.put<void>(`${this.records}/${id}`, request);
  }

  advance(id: string, comment: string | null): Observable<void> {
    return this.http.post<void>(`${this.records}/${id}/advance`, { comment });
  }

  sendBack(id: string, comment: string): Observable<void> {
    return this.http.post<void>(`${this.records}/${id}/send-back`, { comment });
  }

  close(id: string, comment: string | null): Observable<void> {
    return this.http.post<void>(`${this.records}/${id}/close`, { comment });
  }

  attachEvidence(id: string, fileId: string): Observable<{ evidenceId: string }> {
    return this.http.post<{ evidenceId: string }>(`${this.records}/${id}/evidence`, { fileId });
  }

  /** A DELETE: the change-reason interceptor asks the user for the reason. */
  removeEvidence(id: string, evidenceId: string): Observable<void> {
    return this.http.delete<void>(`${this.records}/${id}/evidence/${evidenceId}`);
  }

  linkNonconformance(id: string, ncRef: string): Observable<void> {
    return this.http.put<void>(`${this.records}/${id}/nonconformance`, { ncRef });
  }

  /** A DELETE: the change-reason interceptor asks the user for the reason. */
  unlinkNonconformance(id: string): Observable<void> {
    return this.http.delete<void>(`${this.records}/${id}/nonconformance`);
  }

  void(id: string, reason: string): Observable<void> {
    return this.http.post<void>(`${this.records}/${id}/void`, { reason });
  }
}
