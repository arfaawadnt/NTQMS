import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { TenantsApiService } from '../../core/api/tenants-api.service';
import { MenuView, Tenant } from '../../core/models';
import { MenuViewsComponent } from './menu-views.component';
import { TenantsComponent } from './tenants.component';

const WHO: MenuView = {
  id: 'v-who', code: 'who', name: 'WHO', isSystem: true, version: 1, assignedClients: 2,
  groups: [
    { key: 'qse8', labelKey: 'menu.who.group.qse8', items: [{ page: 'nonconformances', labelKey: 'menu.who.page.nonconformances' }] },
    { key: 'qse3', labelKey: 'menu.who.group.qse3', items: [{ page: 'equipment', labelKey: 'nav.equipment' }, { page: 'reference-standards', labelKey: 'nav.standards' }] },
  ],
};
const STANDARD: MenuView = { id: 'v-std', code: 'nt-standard', name: 'NT Standard', isSystem: true, version: 1, assignedClients: 1, groups: [] };
const LAB: Tenant = {
  id: 't-1', identifier: 'lab', name: 'Lab One', status: 'Active', createdAtUtc: '2026-12-05T00:00:00Z',
  menuViewCode: 'nt-standard', menuViewName: 'NT Standard', menuCustomized: false,
};

describe('MenuViewsComponent', () => {
  function create(api: Partial<TenantsApiService>) {
    TestBed.configureTestingModule({ providers: [{ provide: TenantsApiService, useValue: api }] });
    const fixture = TestBed.createComponent(MenuViewsComponent);
    fixture.detectChanges();
    return fixture;
  }

  it('lists each view with its module, page and client counts', async () => {
    const fixture = create({ menuViews: () => of([STANDARD, WHO]) });
    await fixture.whenStable();
    fixture.detectChanges();

    const cards = fixture.nativeElement.querySelectorAll('section.view');
    expect(cards.length).toBe(2);
    expect(cards[1].querySelector('h2').textContent).toContain('WHO');
    expect(fixture.componentInstance.pageCount(WHO)).toBe(3);
    expect(cards[1].querySelector('.facts').textContent).toContain('who');
  });

  it('shows a view’s modules under the view’s own names only when its layout is opened', async () => {
    const fixture = create({ menuViews: () => of([WHO]) });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.layout')).toBeNull();

    fixture.nativeElement.querySelector('section.view button').click();
    fixture.detectChanges();

    const layout = fixture.nativeElement.querySelector('.layout');
    expect(layout.querySelectorAll('.module').length).toBe(2);
    expect(layout.textContent).toContain('Occurrence Management');
  });

  it('reports a failed load instead of an empty list', async () => {
    const fixture = create({ menuViews: () => throwError(() => new Error('down')) });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.error').textContent).toContain('Unexpected error.');
  });
});

describe('TenantsComponent menu view', () => {
  function create(api: Partial<TenantsApiService>) {
    TestBed.configureTestingModule({ providers: [{ provide: TenantsApiService, useValue: api }] });
    const fixture = TestBed.createComponent(TenantsComponent);
    fixture.detectChanges();
    return fixture;
  }

  it('moves a client to the chosen view and confirms it', async () => {
    const assignMenuView = jasmine.createSpy('assignMenuView').and.returnValue(of(undefined));
    const fixture = create({ list: () => of([LAB]), menuViews: () => of([STANDARD, WHO]), assignMenuView });
    await fixture.whenStable();

    await fixture.componentInstance.assignMenuView(LAB, 'who');

    expect(assignMenuView).toHaveBeenCalledOnceWith('t-1', 'who');
    expect(fixture.componentInstance.viewChanged()).toBe('Lab One → WHO');
  });

  it('does nothing when the client is already on the view', async () => {
    const assignMenuView = jasmine.createSpy('assignMenuView');
    const fixture = create({ list: () => of([LAB]), menuViews: () => of([STANDARD, WHO]), assignMenuView });
    await fixture.whenStable();

    await fixture.componentInstance.assignMenuView(LAB, 'nt-standard');

    expect(assignMenuView).not.toHaveBeenCalled();
  });

  it('sends the chosen view when a client is provisioned', async () => {
    const provision = jasmine.createSpy('provision').and.returnValue(of({ id: 't-2' }));
    const fixture = create({ list: () => of([]), menuViews: () => of([STANDARD, WHO]), provision });
    await fixture.whenStable();
    const component = fixture.componentInstance;
    component.form.setValue({
      identifier: 'who-lab', name: 'WHO Lab', adminEmail: 'admin@who-lab.test',
      adminDisplayName: 'Admin', adminPassword: 'Str0ng-Initial-Pass!', menuViewCode: 'who',
    });

    await component.provision();

    expect(provision.calls.mostRecent().args[0].menuViewCode).toBe('who');
    expect(component.form.controls.menuViewCode.value).toBe('nt-standard');
  });
});
