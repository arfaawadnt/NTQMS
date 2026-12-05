import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  ClientNavigation, CreatedResource, MenuView, ProvisionTenantRequest, SaveClientNavigationRequest, Tenant,
} from '../models';

/** Typed client for the control-plane Tenants API (platform administrators only). */
@Injectable({ providedIn: 'root' })
export class TenantsApiService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiBaseUrl}/tenants`;

  list(): Observable<Tenant[]> {
    return this.http.get<Tenant[]>(this.base);
  }

  provision(body: ProvisionTenantRequest): Observable<CreatedResource> {
    return this.http.post<CreatedResource>(this.base, body);
  }

  /** Every menu view a client can be put on, with its modules and pages. */
  menuViews(): Observable<MenuView[]> {
    return this.http.get<MenuView[]>(`${environment.apiBaseUrl}/platform/menu-views`);
  }

  /** Puts a client on a menu view; its users see the new menu at their next load. */
  assignMenuView(tenantId: string, menuViewCode: string): Observable<void> {
    return this.http.put<void>(`${this.base}/${tenantId}/menu-view`, { menuViewCode });
  }

  /** One client's menu as the designer opens it: its arrangement and the pages left out. */
  clientNavigation(tenantId: string): Observable<ClientNavigation> {
    return this.http.get<ClientNavigation>(`${this.base}/${tenantId}/navigation`);
  }

  /** Saves the client's own arrangement of its menu. */
  saveClientNavigation(tenantId: string, body: SaveClientNavigationRequest): Observable<void> {
    return this.http.put<void>(`${this.base}/${tenantId}/navigation`, body);
  }

  /** Discards the client's own arrangement so that it follows its view again. */
  resetClientNavigation(tenantId: string, body: { reason: string; revision: number }): Observable<void> {
    return this.http.post<void>(`${this.base}/${tenantId}/navigation/reset`, body);
  }
}
