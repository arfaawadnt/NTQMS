import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AuthService } from './auth.service';
import { NavigationMenu } from './models';
import { NavigationService } from './navigation.service';
import { PAGE_CATALOGUE, PAGE_GROUPS } from './page-catalogue';
import { PermissionsService } from './permissions.service';

describe('NavigationService', () => {
  const authenticated = signal(false);
  const platformAdmin = signal(false);
  const granted = signal<string[]>([]);

  beforeEach(() => {
    authenticated.set(false);
    platformAdmin.set(false);
    granted.set([]);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { isAuthenticated: authenticated.asReadonly() } },
        {
          provide: PermissionsService,
          useValue: {
            isPlatformAdmin: platformAdmin.asReadonly(),
            can: (key: string) => granted().includes(key),
          },
        },
      ],
    });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function signIn(): { service: NavigationService; http: HttpTestingController } {
    const service = TestBed.inject(NavigationService);
    authenticated.set(true);
    TestBed.tick();
    return { service, http: TestBed.inject(HttpTestingController) };
  }

  it('draws the menu the server resolved, in the server order, with SPA routes and icons', () => {
    const { service, http } = signIn();
    const menu: NavigationMenu = {
      viewCode: 'custom',
      viewVersion: 3,
      groups: [
        {
          key: 'qpi', labelKey: 'nav.groupImprovement',
          items: [{ page: 'fmea', labelKey: 'nav.fmea' }, { page: 'incidents', labelKey: 'nav.incidents' }],
        },
      ],
    };

    http.expectOne((r) => r.url.endsWith('/navigation')).flush(menu);

    expect(service.groups()).toEqual([{
      key: 'qpi', label: 'nav.groupImprovement',
      items: [
        { path: '/fmea', label: 'nav.fmea', icon: 'fmea' },
        { path: '/incidents', label: 'nav.incidents', icon: 'incidents' },
      ],
    }]);
  });

  it('skips a page key this build does not know and drops a module left empty', () => {
    const { service, http } = signIn();

    http.expectOne((r) => r.url.endsWith('/navigation')).flush({
      viewCode: 'newer', viewVersion: 1,
      groups: [
        { key: 'a', labelKey: 'nav.groupRisk', items: [{ page: 'not-shipped-yet', labelKey: 'x' }] },
        { key: 'b', labelKey: 'nav.groupDocs', items: [{ page: 'documents', labelKey: 'nav.documents' }, { page: 'not-shipped-yet', labelKey: 'x' }] },
      ],
    } satisfies NavigationMenu);

    expect(service.groups().map((g) => g.key)).toEqual(['b']);
    expect(service.groups()[0].items.map((i) => i.path)).toEqual(['/documents']);
  });

  it('falls back to the NT Standard menu, gated by privileges, when the request fails', () => {
    const { service, http } = signIn();
    granted.set(['users.view']);

    http.expectOne((r) => r.url.endsWith('/navigation'))
      .flush({ title: 'No menu view is available yet.', code: 'MNV-404' }, { status: 404, statusText: 'Not Found' });

    const groups = service.groups();
    // Every page of the Registers module needs registers.view, which this user lacks, so the module is dropped.
    expect(groups.map((g) => g.key)).toEqual(PAGE_GROUPS.map((g) => g.key).filter((key) => key !== 'registers'));
    const admin = groups.find((g) => g.key === 'admin');
    expect(admin?.items.map((i) => i.path)).toEqual(['/settings/security', '/reference-data', '/users']);
  });

  it('does not ask for a tenant menu on the platform control plane', () => {
    platformAdmin.set(true);
    signIn();

    TestBed.inject(HttpTestingController).expectNone((r) => r.url.endsWith('/navigation'));
  });

  it('places every catalogue page in a known module exactly once', () => {
    const groupKeys = new Set(PAGE_GROUPS.map((g) => g.key));
    const pageKeys = PAGE_CATALOGUE.map((p) => p.page);

    expect(new Set(pageKeys).size).toBe(pageKeys.length);
    expect(PAGE_CATALOGUE.every((p) => groupKeys.has(p.group))).toBeTrue();
  });

  it('names a page as the client’s menu names it, and leaves a built-in name alone', () => {
    const { service, http } = signIn();

    http.expectOne((r) => r.url.endsWith('/navigation')).flush({
      viewCode: 'who', viewVersion: 1,
      groups: [{
        key: 'custom-1', labelKey: null, label: { en: 'Failure Analysis', ar: null, fr: null },
        items: [
          { page: 'fmea', labelKey: 'nav.fmea', label: { en: 'FMEA Register', ar: null, fr: null } },
          { page: 'nonconformances', labelKey: 'menu.who.page.nonconformances' },
          { page: 'risks', labelKey: 'nav.risks' },
        ],
      }],
    } as NavigationMenu);

    expect(service.clientPageName('/fmea')).toBe('FMEA Register');
    expect(service.clientPageName('/nonconformances')).toBe('Occurrence Management');
    expect(service.clientPageName('/risks')).toBeNull();
    expect(service.clientPageName('/incidents')).toBeNull();
    expect(service.pageName('/fmea', 'nav.fmea')).toBe('FMEA Register');
    expect(service.pageName('/incidents', 'nav.incidents')).toBe('Incidents');
    expect(service.moduleOf('/fmea')?.key).toBe('custom-1');
    expect(service.moduleOf('/incidents')).toBeUndefined();
  });
});
