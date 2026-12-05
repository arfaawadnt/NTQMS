import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { NavigationMenu } from '../models';

/** Typed client for the caller's own menu (one method per endpoint). */
@Injectable({ providedIn: 'root' })
export class NavigationApiService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiBaseUrl}/navigation`;

  /** The menu view assigned to the caller's client, filtered to the pages their role is offered. */
  mine(): Observable<NavigationMenu> {
    return this.http.get<NavigationMenu>(this.base);
  }
}
