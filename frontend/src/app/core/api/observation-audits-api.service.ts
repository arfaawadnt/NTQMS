import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  CreatedResource, DEFAULT_PAGE_SIZE, ObservationAuditDetail, ObservationAuditListItem, ObservationCompliance,
  ObservationTool, Paged, RecordObservationAuditRequest,
} from '../models';

/** Typed client for the observation audits API. One method per backend endpoint. */
@Injectable({ providedIn: 'root' })
export class ObservationAuditsApiService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiBaseUrl}/observation-audits`;

  tools(): Observable<ObservationTool[]> { return this.http.get<ObservationTool[]>(`${this.base}/tools`); }

  list(toolCode?: string, status?: string, page = 1, pageSize = DEFAULT_PAGE_SIZE): Observable<Paged<ObservationAuditListItem>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (toolCode) { params = params.set('toolCode', toolCode); }
    if (status) { params = params.set('status', status); }
    return this.http.get<Paged<ObservationAuditListItem>>(this.base, { params });
  }

  get(id: string): Observable<ObservationAuditDetail> { return this.http.get<ObservationAuditDetail>(`${this.base}/${id}`); }

  compliance(toolCode: string): Observable<ObservationCompliance> {
    return this.http.get<ObservationCompliance>(`${this.base}/compliance`, { params: new HttpParams().set('toolCode', toolCode) });
  }

  record(body: RecordObservationAuditRequest): Observable<CreatedResource> { return this.http.post<CreatedResource>(this.base, body); }

  void(id: string, reason: string): Observable<void> { return this.http.post<void>(`${this.base}/${id}/void`, { reason }); }
}
