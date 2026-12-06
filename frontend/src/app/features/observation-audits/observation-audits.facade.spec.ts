import { TestBed } from '@angular/core/testing';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ObservationAuditsFacade } from './observation-audits.facade';
import { ObservationAuditDetail, ObservationAuditListItem, ObservationCompliance, Paged } from '../../core/models';
import { environment } from '../../../environments/environment';

/**
 * Observation audits: a tool opens with its figures and first page of audits,
 * every write reloads the figures, and a refusal surfaces the server's own
 * explanation without touching what is on screen.
 */
describe('ObservationAuditsFacade', () => {
  let facade: ObservationAuditsFacade;
  let http: HttpTestingController;
  const base = `${environment.apiBaseUrl}/observation-audits`;
  const indicators = `${environment.apiBaseUrl}/indicators`;
  const tick = () => new Promise((r) => setTimeout(r));

  const item = (id: string): ObservationAuditListItem => ({
    id, auditRef: `OBS-2026-${id}`, toolCode: 'hand-hygiene', unit: 'ICU', observedOn: '2026-12-05',
    opportunities: 20, compliant: 15, compliancePercent: 75, status: 'Recorded',
  });
  const page = (ids: string[], total: number, hasMore: boolean): Paged<ObservationAuditListItem> =>
    ({ items: ids.map(item), total, page: 1, pageSize: 50, hasMore });
  const compliance = (audits: number): ObservationCompliance => ({
    toolCode: 'hand-hygiene', from: '2026-01-01', to: '2026-12-31', audits, opportunities: 20 * audits, compliant: 15 * audits,
    compliancePercent: audits === 0 ? null : 75,
    byUnitAndMonth: audits === 0 ? [] : [{ unit: 'ICU', month: '2026-12-01', audits, opportunities: 20 * audits, compliant: 15 * audits, compliancePercent: 75 }],
    byCriterion: [],
  });
  const detail = (status: 'Recorded' | 'Voided'): ObservationAuditDetail => ({
    ...item('0001'), status, departmentId: null, observerUserId: 'u1', observerName: 'Admin', notes: null,
    voidReason: status === 'Voided' ? 'Entered twice' : null, voidedAtUtc: null,
    counts: [{ criterionKey: 'before-patient', opportunities: 20, compliant: 15 }],
  });

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withXhr()), provideHttpClientTesting()],
    });
    facade = TestBed.inject(ObservationAuditsFacade);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  /** Answers the two requests that open a tool. */
  async function answerOpen(audits: number, ids: string[], total: number, hasMore: boolean): Promise<void> {
    http.expectOne((r) => r.url === `${base}/compliance` && r.params.get('toolCode') === 'hand-hygiene').flush(compliance(audits));
    await tick();
    http.expectOne((r) => r.url === base && r.params.get('page') === '1').flush(page(ids, total, hasMore));
    await tick();
  }

  it('opens a tool with its figures and first page, then appends the next page', async () => {
    const opening = facade.open('hand-hygiene', 'Recorded');
    await answerOpen(3, ['1', '2'], 3, true);
    await opening;

    expect(facade.compliance()?.compliancePercent).toBe(75);
    expect(facade.audits().length).toBe(2);
    expect(facade.hasMore()).toBe(true);

    const more = facade.loadMore();
    const next = http.expectOne((r) => r.url === base && r.params.get('page') === '2');
    expect(next.request.params.get('status')).toBe('Recorded');
    expect(next.request.params.get('toolCode')).toBe('hand-hygiene');
    next.flush({ ...page(['3'], 3, false), page: 2 });
    await more;

    expect(facade.audits().map((a) => a.id)).toEqual(['1', '2', '3']);
    expect(facade.hasMore()).toBe(false);
  });

  it('reloads the figures after an audit is recorded', async () => {
    const recording = facade.record({
      toolCode: 'hand-hygiene', unit: 'ICU', observedOn: '2026-12-05',
      counts: [{ criterionKey: 'before-patient', opportunities: 20, compliant: 15 }], notes: null, departmentId: null,
    });
    const post = http.expectOne((r) => r.method === 'POST' && r.url === base);
    expect(post.request.body.counts.length).toBe(1);
    post.flush({ id: 'new' });
    await tick();
    await answerOpen(1, ['new'], 1, false);

    expect(await recording).toBe('new');
    expect(facade.compliance()?.audits).toBe(1);
  });

  it('voids with the reason, refreshes the open audit and the figures', async () => {
    const opening = facade.open('hand-hygiene');
    await answerOpen(1, ['0001'], 1, false);
    await opening;

    const voiding = facade.void('0001', 'Entered twice');
    const post = http.expectOne(`${base}/0001/void`);
    expect(post.request.body).toEqual({ reason: 'Entered twice' });
    post.flush(null);
    await tick();
    http.expectOne(`${base}/0001`).flush(detail('Voided'));
    await tick();
    await answerOpen(0, [], 0, false);

    expect(await voiding).toBe(true);
    expect(facade.selected()?.status).toBe('Voided');
    expect(facade.compliance()?.compliancePercent).toBeNull();
  });

  it('shows the server’s explanation when a write is refused and leaves the screen as it was', async () => {
    const opening = facade.open('hand-hygiene');
    await answerOpen(1, ['0001'], 1, false);
    await opening;

    const voiding = facade.void('0001', 'Again');
    http.expectOne(`${base}/0001/void`).flush(
      { title: 'This audit is already voided.', code: 'OBS-011' }, { status: 409, statusText: 'Conflict' });

    expect(await voiding).toBe(false);
    expect(facade.error()).toBe('This audit is already voided.');
    expect(facade.compliance()?.audits).toBe(1);
  });

  it('sends a period to an indicator and reports a refusal', async () => {
    const body = { toolCode: 'hand-hygiene', period: '2026-12-06', unit: null };

    const sending = facade.sendToIndicator('ind1', body);
    const post = http.expectOne(`${indicators}/ind1/measurements/from-observations`);
    expect(post.request.body).toEqual(body);
    post.flush({ measurementId: 'm1' });
    expect(await sending).toBe(true);

    const again = facade.sendToIndicator('ind1', body);
    http.expectOne(`${indicators}/ind1/measurements/from-observations`).flush(
      { title: 'A measurement for 2026-12-01 already exists.', code: 'IND-016' }, { status: 422, statusText: 'Unprocessable' });
    expect(await again).toBe(false);
    expect(facade.error()).toBe('A measurement for 2026-12-01 already exists.');
  });
});
