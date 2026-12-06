import { TestBed } from '@angular/core/testing';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { LinkedRegisterRecordsComponent } from './linked-register-records.component';
import { PermissionsService } from '../../core/permissions.service';
import { LinkedRegisterRecord } from '../../core/models';
import { environment } from '../../../environments/environment';

describe('LinkedRegisterRecordsComponent', () => {
  const url = `${environment.apiBaseUrl}/register-records/by-source`;
  const text = (en: string) => ({ en, ar: en, fr: en });
  const record: LinkedRegisterRecord = {
    id: 'r1', registerCode: 'oot-impact-assessments', registerName: text('Out-of-Tolerance Impact Assessments'),
    recordRef: 'OOT-2026-0001', title: 'Balance out of tolerance', stageLabel: text('Draft'), status: 'Open',
    sourceId: 'e1', sourceRef: 'EQ-0001 — Analyser A', createdAtUtc: '2026-12-06T09:00:00Z',
  };
  const tick = () => new Promise((r) => setTimeout(r));

  function setup(granted: string[], inputs: Record<string, string>) {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withXhr()), provideHttpClientTesting(), provideRouter([]),
        { provide: PermissionsService, useValue: { can: (key: string) => granted.includes(key) } },
      ],
    });
    const fixture = TestBed.createComponent(LinkedRegisterRecordsComponent);
    fixture.componentRef.setInput('kind', inputs['kind']);
    fixture.componentRef.setInput('register', inputs['register']);
    fixture.componentRef.setInput('titleKey', 'nav.reg.ootImpactAssessments');
    if (inputs['sourceId']) { fixture.componentRef.setInput('sourceId', inputs['sourceId']); }
    if (inputs['parentId']) { fixture.componentRef.setInput('parentId', inputs['parentId']); }
    fixture.detectChanges();
    return { fixture, http: TestBed.inject(HttpTestingController), el: fixture.nativeElement as HTMLElement };
  }

  it('lists the records raised against the source and offers to raise another', async () => {
    const { fixture, http, el } = setup(
      ['registers.view', 'registers.create'], { kind: 'Equipment', register: 'oot-impact-assessments', sourceId: 'e1' });

    const request = http.expectOne((r) => r.url === url);
    expect(request.request.params.get('kind')).toBe('Equipment');
    expect(request.request.params.get('sourceId')).toBe('e1');
    expect(request.request.params.has('parentId')).toBeFalse();
    request.flush([record]);
    await tick();
    fixture.detectChanges();

    expect(el.querySelector('tbody a')?.textContent).toContain('OOT-2026-0001');
    expect(el.querySelector('tbody a')?.getAttribute('href')).toBe('/registers/oot-impact-assessments/r1');
    expect(el.querySelector('.head a')?.getAttribute('href')).toBe('/registers/oot-impact-assessments?source=e1');
    http.verify();
  });

  it('asks by QC profile, names each run, and offers no new record from the profile', async () => {
    const { fixture, http, el } = setup(
      ['registers.view', 'registers.create'], { kind: 'QcRun', register: 'qc-exceptions', parentId: 'p1' });

    const request = http.expectOne((r) => r.url === url);
    expect(request.request.params.get('parentId')).toBe('p1');
    expect(request.request.params.has('sourceId')).toBeFalse();
    request.flush([{ ...record, registerCode: 'qc-exceptions', sourceRef: 'Glucose · Analyser A · 1-3s' }]);
    await tick();
    fixture.detectChanges();

    expect(el.querySelector('tbody')?.textContent).toContain('Glucose · Analyser A · 1-3s');
    expect(el.querySelector('.head a')).toBeNull();
    http.verify();
  });

  it('draws nothing and asks for nothing when the user may not see registers', () => {
    const { http, el } = setup([], { kind: 'Equipment', register: 'oot-impact-assessments', sourceId: 'e1' });

    http.expectNone((r) => r.url === url);
    expect(el.querySelector('section')).toBeNull();
  });

  it('says so when the records cannot be loaded', async () => {
    const { fixture, http, el } = setup(['registers.view'], { kind: 'Equipment', register: 'oot-impact-assessments', sourceId: 'e1' });

    http.expectOne((r) => r.url === url).flush('no', { status: 500, statusText: 'Server Error' });
    await tick();
    fixture.detectChanges();

    expect(el.querySelector('.error')).not.toBeNull();
    expect(el.querySelector('.head a')).toBeNull();
  });
});
