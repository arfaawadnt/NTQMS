import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { CreatedResource, MenuView, ProvisionTenantRequest, Tenant } from '../models';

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
}
