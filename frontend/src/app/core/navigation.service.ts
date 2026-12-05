import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { catchError, of } from 'rxjs';
import { NavigationApiService } from './api/navigation-api.service';
import { AuthService } from './auth.service';
import { I18nService } from './i18n.service';
import { MenuLabel, NavigationMenu } from './models';
import { PAGE_CATALOGUE, PAGE_GROUPS, PageEntry } from './page-catalogue';
import { PermissionsService } from './permissions.service';

/** One sidebar destination: route, i18n label key, and its descriptive icon. */
export interface NavItem {
  path: string;
  label: string;
  icon: string;
  /** The client's own name for the page; shown instead of `label` when present. */
  text?: MenuLabel | null;
}

/** A collapsible sidebar group. */
export interface NavGroup {
  key: string;
  label: string;
  items: NavItem[];
  /** The client's own name for the module; shown instead of `label` when present. */
  text?: MenuLabel | null;
}

/**
 * The tenant user's sidebar, resolved from the menu view the server assigns to
 * their client (`GET /navigation`). The server decides which modules exist, what
 * they hold and in which order; this service only attaches the route and icon
 * each page key maps to in the SPA's own catalogue.
 *
 * The menu is presentation, never a security boundary — a page absent from it
 * is hidden, not protected; the server enforces permissions on every call.
 *
 * If the menu cannot be fetched the sidebar falls back to the built-in NT
 * Standard arrangement filtered by the user's privileges, so a failed request
 * never leaves the application without navigation.
 */
@Injectable({ providedIn: 'root' })
export class NavigationService {
  private readonly api = inject(NavigationApiService);
  private readonly auth = inject(AuthService);
  private readonly perms = inject(PermissionsService);
  private readonly i18n = inject(I18nService);

  private readonly menu = signal<NavigationMenu | null>(null);

  private readonly pages = new Map<string, PageEntry>(PAGE_CATALOGUE.map((p) => [p.page, p]));
  private readonly builtInNames = new Map<string, string>(PAGE_CATALOGUE.map((p) => [p.path, p.label]));

  /** The sidebar groups to draw; empty groups are never returned. */
  readonly groups = computed<NavGroup[]>(() => {
    const menu = this.menu();
    return (menu ? this.fromServer(menu) : this.standard()).filter((g) => g.items.length > 0);
  });

  /** Where each offered page sits in the user's menu, by route. */
  private readonly placed = computed(() => {
    const byPath = new Map<string, { item: NavItem; group: NavGroup }>();
    for (const group of this.groups()) {
      for (const item of group.items) {
        byPath.set(item.path, { item, group });
      }
    }
    return byPath;
  });

  /**
   * The name this client's menu gives the page at `path`, or null when the page
   * keeps its built-in name (or is not in the menu). Screens that title
   * themselves use this so a renamed page reads the same everywhere.
   */
  clientPageName(path: string): string | null {
    const item = this.placed().get(path)?.item;
    if (!item || (!item.text && item.label === this.builtInNames.get(path))) {
      return null;
    }
    return this.i18n.label(item.text, item.label);
  }

  /** The page's name as the user's menu shows it; `builtInKey` names a page the menu does not hold. */
  pageName(path: string, builtInKey: string): string {
    return this.clientPageName(path) ?? this.i18n.t(builtInKey);
  }

  /** The module the user's menu files the page under, if the menu holds the page. */
  moduleOf(path: string): NavGroup | undefined {
    return this.placed().get(path)?.group;
  }

  constructor() {
    effect(() => {
      if (!this.auth.isAuthenticated()) {
        this.menu.set(null);
        return;
      }

      if (this.perms.isPlatformAdmin()) {
        return; // The control plane has its own fixed menu; no tenant view applies.
      }

      this.api.mine()
        .pipe(catchError(() => of(null)))
        .subscribe((menu) => this.menu.set(menu));
    });
  }

  /**
   * Maps the server's menu onto routes and icons. A page key this build does not
   * know (the server is newer than the cached SPA) is skipped rather than drawn
   * as a dead link.
   */
  private fromServer(menu: NavigationMenu): NavGroup[] {
    return menu.groups.map((group) => ({
      key: group.key,
      label: group.labelKey ?? '',
      ...(group.label ? { text: group.label } : {}),
      items: group.items.flatMap((item) => {
        const page = this.pages.get(item.page);
        return page ? [{ path: page.path, label: item.labelKey, icon: page.icon, ...(item.label ? { text: item.label } : {}) }] : [];
      }),
    }));
  }

  /** The built-in NT Standard arrangement, gated by the user's own privileges. */
  private standard(): NavGroup[] {
    return PAGE_GROUPS.map((group) => ({
      key: group.key,
      label: group.label,
      items: PAGE_CATALOGUE
        .filter((p) => p.group === group.key && (!p.permission || this.perms.can(p.permission)))
        .map((p) => ({ path: p.path, label: p.label, icon: p.icon })),
    }));
  }
}
