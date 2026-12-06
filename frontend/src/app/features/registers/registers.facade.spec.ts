import { TestBed } from '@angular/core/testing';
import { FormBuilder } from '@angular/forms';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { RegistersFacade } from './registers.facade';
import { Paged, RegisterDefinition, RegisterRecordDetail, RegisterRecordListItem } from '../../core/models';
import { registerControls, registerValues } from '../../shared/ui/register-fields.component';
import { environment } from '../../../environments/environment';

/**
 * Register engine: a register opens with its definition and first page of
 * records, further pages append, a write refreshes the open record, and a
 * refusal surfaces the server's own explanation.
 */
describe('RegistersFacade', () => {
  let facade: RegistersFacade;
  let http: HttpTestingController;
  const registers = `${environment.apiBaseUrl}/registers`;
  const records = `${environment.apiBaseUrl}/register-records`;
  const tick = () => new Promise((r) => setTimeout(r));

  const text = (en: string) => ({ en, ar: en, fr: en });
  const definition: RegisterDefinition = {
    id: 'd1', code: 'reagent-lot-acceptance', version: 1, name: text('Reagent Lot Acceptance'), refPrefix: 'RLA',
    frameworks: [],
    fields: [
      { key: 'reagent', label: text('Reagent'), type: 'Text', required: true, choices: [] },
      { key: 'remarks', label: text('Remarks'), type: 'LongText', required: false, choices: [] },
    ],
    stages: [{ key: 'open', label: text('Open') }, { key: 'completed', label: text('Completed') }],
    confidential: false, source: null,
  };
  const item = (id: string): RegisterRecordListItem => ({
    id, recordRef: `RLA-2026-${id}`, title: `Lot ${id}`, stageKey: 'open', stageLabel: text('Open'), status: 'Open',
    ownerUserId: null, dueDate: null, createdAtUtc: '2026-12-06T09:00:00Z',
  });
  const page = (ids: string[], total: number, hasMore: boolean): Paged<RegisterRecordListItem> =>
    ({ items: ids.map(item), total, page: 1, pageSize: 50, hasMore });
  const detail: RegisterRecordDetail = {
    id: 'r1', recordRef: 'RLA-2026-0001', title: 'Lot 1', values: { reagent: 'Glucose' }, stageKey: 'open',
    status: 'Open', ownerUserId: null, dueDate: null, voidReason: null, createdAtUtc: '2026-12-06T09:00:00Z',
    createdBy: 'Admin', definition, history: [], evidence: [], linkedNcId: null, linkedNcRef: null,
    sourceKind: null, sourceId: null, sourceRef: null,
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withXhr()), provideHttpClientTesting()],
    });
    facade = TestBed.inject(RegistersFacade);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function open(status?: string, search?: string): Promise<void> {
    const done = facade.openRegister('reagent-lot-acceptance', status, search);
    http.expectOne(`${registers}/reagent-lot-acceptance`).flush(definition);
    await tick();
    http.expectOne((r) => r.url === `${registers}/reagent-lot-acceptance/records`).flush(page(['1', '2'], 3, true));
    await done;
  }

  it('opens a register with its definition and the first page of records', async () => {
    await open();

    expect(facade.definition()?.refPrefix).toBe('RLA');
    expect(facade.list().map((r) => r.id)).toEqual(['1', '2']);
    expect(facade.total()).toBe(3);
    expect(facade.hasMore()).toBeTrue();
  });

  it('asks for the next page with the same filter and appends it', async () => {
    const opening = facade.openRegister('reagent-lot-acceptance', 'Open', 'glucose');
    http.expectOne(`${registers}/reagent-lot-acceptance`).flush(definition);
    await tick();
    http.expectOne((r) => r.params.get('status') === 'Open' && r.params.get('search') === 'glucose' && r.params.get('page') === '1')
      .flush(page(['1', '2'], 3, true));
    await opening;

    const more = facade.loadMore();
    http.expectOne((r) => r.params.get('status') === 'Open' && r.params.get('search') === 'glucose' && r.params.get('page') === '2')
      .flush(page(['3'], 3, false));
    await more;

    expect(facade.list().map((r) => r.id)).toEqual(['1', '2', '3']);
    expect(facade.hasMore()).toBeFalse();
  });

  it('clears the previous register’s records while another register loads', async () => {
    await open();

    const done = facade.openRegister('external-documents');
    expect(facade.list()).toEqual([]);
    expect(facade.definition()).toBeNull();

    http.expectOne(`${registers}/external-documents`).flush({ ...definition, code: 'external-documents' });
    await tick();
    http.expectOne(`${registers}/external-documents/records?page=1&pageSize=50`).flush(page([], 0, false));
    await done;
  });

  it('refreshes the open record after it is closed', async () => {
    const done = facade.close('r1');
    const request = http.expectOne(`${records}/r1/close`);
    expect(request.request.body).toEqual({ comment: null });
    request.flush(null);
    await tick();
    http.expectOne(`${records}/r1`).flush({ ...detail, status: 'Closed', stageKey: 'completed' });
    await done;

    expect(facade.selected()?.status).toBe('Closed');
    expect(facade.error()).toBe('');
  });

  it('surfaces the server’s explanation when an edit is refused and reports the edit as not saved', async () => {
    const done = facade.update('r1', { title: 'Lot 1', values: { reagent: null }, ownerUserId: null, dueDate: null });
    http.expectOne(`${records}/r1`).flush(
      { title: "'Reagent' is required.", code: 'REG-021' },
      { status: 422, statusText: 'Unprocessable Entity' });

    expect(await done).toBeFalse();
    expect(facade.error()).toBe("'Reagent' is required.");
  });

  it('uploads a file, attaches it as evidence and refreshes the record', async () => {
    const files = `${environment.apiBaseUrl}/files`;
    const done = facade.attachEvidence('r1', new File(['%PDF-1.4'], 'certificate.pdf', { type: 'application/pdf' }));

    http.expectOne(files).flush({ id: 'f1', fileName: 'certificate.pdf', sha256: 'a', sizeBytes: 8 });
    await tick();
    const attach = http.expectOne(`${records}/r1/evidence`);
    expect(attach.request.body).toEqual({ fileId: 'f1' });
    attach.flush({ evidenceId: 'e1' });
    await tick();
    http.expectOne(`${records}/r1`).flush({
      ...detail,
      evidence: [{ id: 'e1', fileId: 'f1', fileName: 'certificate.pdf', addedByUserId: 'u1', addedAtUtc: '2026-12-06T09:00:00Z' }],
    });
    await done;

    expect(facade.selected()?.evidence.map((e) => e.fileName)).toEqual(['certificate.pdf']);
  });

  it('keeps the record as it was and shows the reason when a nonconformance number is not found', async () => {
    const done = facade.linkNonconformance('r1', 'NC-0000-0000');
    http.expectOne(`${records}/r1/nonconformance`).flush(
      { title: "No nonconformance has the number 'NC-0000-0000'.", code: 'REG-048' },
      { status: 422, statusText: 'Unprocessable Entity' });
    await done;

    expect(facade.error()).toBe("No nonconformance has the number 'NC-0000-0000'.");
    expect(facade.selected()).toBeNull();
  });

  it('loads what a record can be raised against, narrowed by a search term or to one id', async () => {
    const searched = facade.loadSources('oot-impact-assessments', 'analyser');
    const bySearch = http.expectOne((r) => r.url === `${registers}/oot-impact-assessments/sources`);
    expect(bySearch.request.params.get('search')).toBe('analyser');
    expect(bySearch.request.params.has('id')).toBeFalse();
    bySearch.flush([{ id: 'e1', label: 'EQ-0001 — Analyser A' }]);
    await searched;
    expect(facade.sources()).toEqual([{ id: 'e1', label: 'EQ-0001 — Analyser A' }]);

    const one = facade.loadSources('oot-impact-assessments', undefined, 'e2');
    expect(facade.sources()).toEqual([]);
    const byId = http.expectOne((r) => r.url === `${registers}/oot-impact-assessments/sources`);
    expect(byId.request.params.get('id')).toBe('e2');
    byId.flush([]);
    await one;
    expect(facade.sources()).toEqual([]);
  });

  it('sends the chosen source with a new record', async () => {
    const created = facade.create('oot-impact-assessments', {
      title: 'Balance out of tolerance', values: {}, ownerUserId: null, dueDate: null, sourceId: 'e1',
    });
    const post = http.expectOne(`${registers}/oot-impact-assessments/records`);
    expect(post.request.body.sourceId).toBe('e1');
    post.flush({ id: 'r9' });
    expect(await created).toBe('r9');
  });

  it('builds one control per field, required where the register says so, and sends empty fields as null', () => {
    const fb = TestBed.inject(FormBuilder);

    const controls = registerControls(fb, definition.fields, { reagent: 'Glucose' });

    expect(Object.keys(controls.controls)).toEqual(['reagent', 'remarks']);
    expect(controls.valid).toBeTrue();
    controls.controls['reagent'].setValue('');
    expect(controls.valid).toBeFalse();
    controls.controls['reagent'].setValue('  Urea  ');
    controls.controls['remarks'].setValue('   ');
    expect(registerValues(controls)).toEqual({ reagent: 'Urea', remarks: null });
  });
});
