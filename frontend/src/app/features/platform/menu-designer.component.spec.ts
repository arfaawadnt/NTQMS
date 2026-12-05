import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { TenantsApiService } from '../../core/api/tenants-api.service';
import { ClientNavigation, SaveClientNavigationRequest } from '../../core/models';
import { MenuDesignerComponent } from './menu-designer.component';

function navigation(overrides: Partial<ClientNavigation> = {}): ClientNavigation {
  return {
    clientId: 't-1', clientName: 'Lab One', viewCode: 'nt-standard', viewName: 'NT Standard', viewVersion: 1,
    isCustomized: false, baseViewVersion: null, revision: 3, changeReason: null,
    groups: [
      { key: 'risk', labelKey: 'nav.groupRisk', items: [{ page: 'risks', labelKey: 'nav.risks' }, { page: 'fmea', labelKey: 'nav.fmea' }] },
      { key: 'admin', labelKey: 'nav.groupAdmin', items: [{ page: 'users', labelKey: 'nav.users' }] },
    ],
    hidden: [{ page: 'mortality-review', labelKey: 'nav.mortalityReview' }],
    alwaysOffered: ['security-settings', 'users', 'roles'],
    ...overrides,
  };
}

describe('MenuDesignerComponent', () => {
  let save: jasmine.Spy;
  let reset: jasmine.Spy;

  async function create(loaded: ClientNavigation = navigation()) {
    save = jasmine.createSpy('saveClientNavigation').and.returnValue(of(undefined));
    reset = jasmine.createSpy('resetClientNavigation').and.returnValue(of(undefined));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id: 't-1' }) } } },
        {
          provide: TenantsApiService,
          useValue: { clientNavigation: () => of(loaded), saveClientNavigation: save, resetClientNavigation: reset },
        },
      ],
    });
    const fixture = TestBed.createComponent(MenuDesignerComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  const sent = (): SaveClientNavigationRequest => save.calls.mostRecent().args[1];

  it('opens on the client’s current arrangement with nothing to save', async () => {
    const fixture = await create();
    const c = fixture.componentInstance;

    expect(c.groups().map((g) => g.key)).toEqual(['risk', 'admin']);
    expect(c.hidden().map((i) => i.page)).toEqual(['mortality-review']);
    expect(c.dirty()).toBeFalse();
    expect(c.canSave()).toBeFalse();
    expect(fixture.nativeElement.querySelectorAll('section.module').length).toBe(2);
  });

  it('needs a reason before a change can be saved', async () => {
    const c = (await create()).componentInstance;

    c.moveItem(0, 0, 1);
    expect(c.canSave()).toBeFalse();

    c.reason.set('Client request');
    expect(c.canSave()).toBeTrue();
  });

  it('saves the whole arrangement: order, moves, names, hidden pages, reason and revision', async () => {
    const c = (await create()).componentInstance;

    c.moveItemTo(0, 1, 'admin');            // fmea → admin
    c.nameItem(1, 1, 'en', ' Failure analysis ');
    c.nameGroup(0, 'ar', 'المخاطر');
    c.hide(0, 0);                           // risks hidden
    c.unhide(0, 'risk');                    // mortality-review back into risk
    c.moveGroup(0, 1);                      // admin first
    c.reason.set('  Client request  ');
    await c.save();

    expect(save).toHaveBeenCalledTimes(1);
    expect(save.calls.mostRecent().args[0]).toBe('t-1');
    expect(sent()).toEqual({
      groups: [
        { key: 'admin', label: null, items: [
          { page: 'users', label: null },
          { page: 'fmea', label: { en: 'Failure analysis', ar: null, fr: null } },
        ] },
        { key: 'risk', label: { en: null, ar: 'المخاطر', fr: null }, items: [{ page: 'mortality-review', label: null }] },
      ],
      hidden: ['risks'],
      reason: 'Client request',
      revision: 3,
    });
    expect(c.notice()).toContain('Menu saved');
  });

  it('will not hide a page the client administers itself with', async () => {
    const fixture = await create();

    const adminRow = fixture.nativeElement.querySelectorAll('section.module')[1].querySelector('li');
    expect(adminRow.textContent).toContain('Always shown');
    expect(fixture.componentInstance.isRequired('users')).toBeTrue();
    expect(fixture.componentInstance.isRequired('fmea')).toBeFalse();
  });

  it('a new module must be named in English, and only an empty module can be removed', async () => {
    const c = (await create()).componentInstance;
    c.reason.set('Client request');

    c.addGroup();
    expect(c.groups()[2].key).toBe('custom-1');
    expect(c.canSave()).toBeFalse();

    c.nameGroup(2, 'en', 'Lab safety');
    expect(c.canSave()).toBeTrue();

    c.removeGroup(0);                       // has pages — stays
    expect(c.groups().length).toBe(3);
    c.removeGroup(2);                       // empty — goes
    expect(c.groups().map((g) => g.key)).toEqual(['risk', 'admin']);
  });

  it('resets only a customised menu, with a reason', async () => {
    const c = (await create(navigation({ isCustomized: true }))).componentInstance;
    expect(c.canReset()).toBeFalse();

    c.reason.set('Back to standard');
    await c.reset();

    expect(reset).toHaveBeenCalledOnceWith('t-1', { reason: 'Back to standard', revision: 3 });
  });

  it('shows the server’s explanation when a save is refused and keeps the draft', async () => {
    const c = (await create()).componentInstance;
    save.and.returnValue(throwError(() => new HttpErrorResponse({
      status: 422, error: { title: 'Rule violated', detail: 'This client’s menu was changed by someone else.' },
    })));
    c.moveItem(0, 0, 1);
    c.reason.set('Client request');

    await c.save();

    expect(c.error()).toBe('This client’s menu was changed by someone else.');
    expect(c.groups()[0].items.map((i) => i.page)).toEqual(['fmea', 'risks']);
    expect(c.dirty()).toBeTrue();
  });
});
