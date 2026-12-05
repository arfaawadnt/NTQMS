import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ExportsApiService } from '../../core/api/exports-api.service';
import { HELP_TOPICS } from '../../core/help/help-content';
import { I18nService } from '../../core/i18n.service';
import { ManualExportRequest } from '../../core/models';
import { NavGroup, NavigationService } from '../../core/navigation.service';
import { ManualComponent } from './manual.component';

describe('ManualComponent', () => {
  let manualPdf: jasmine.Spy;

  function create(groups: NavGroup[]) {
    manualPdf = jasmine.createSpy('manualPdf').and.resolveTo(undefined);
    const placed = new Map(groups.flatMap((g) => g.items.map((i) => [i.path, { item: i, group: g }] as const)));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: ExportsApiService, useValue: { manualPdf } },
        {
          provide: NavigationService,
          useFactory: () => {
            const i18n = TestBed.inject(I18nService);
            return {
              groups: () => groups,
              moduleOf: (path: string) => placed.get(path)?.group,
              clientPageName: () => null,
              pageName: (path: string, key: string) => i18n.label(placed.get(path)?.item.text, key),
            };
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(ManualComponent);
    fixture.detectChanges();
    return fixture;
  }

  const CLIENT_MENU: NavGroup[] = [
    {
      key: 'custom-1', label: '', text: { en: 'Failure Analysis', ar: null, fr: null },
      items: [{ path: '/fmea', label: 'nav.fmea', icon: 'fmea', text: { en: 'FMEA Register', ar: null, fr: null } }],
    },
    { key: 'improvement', label: 'nav.groupImprovement', items: [{ path: '/incidents', label: 'nav.incidents', icon: 'incidents' }] },
  ];

  it('files topics under the client’s modules first, under the client’s names', () => {
    const c = create(CLIENT_MENU).componentInstance;
    const sections = c.sections();

    expect(sections[0].title).toBe('Failure Analysis');
    expect(sections[0].topics.map((t) => t.route)).toEqual(['/fmea']);
    expect(c.name(sections[0].topics[0])).toBe('FMEA Register');
  });

  it('keeps every topic, joining a page the menu does not hold to the module with its built-in name', () => {
    const sections = create(CLIENT_MENU).componentInstance.sections();

    expect(sections.flatMap((s) => s.topics).length).toBe(HELP_TOPICS.length);
    const improvement = sections.filter((s) => s.title === 'Quality & Improvement');
    expect(improvement.length).toBe(1);
    expect(improvement[0].topics.map((t) => t.route)).toContain('/nonconformances');
    expect(sections.filter((s) => s.title === 'Risk & Governance').length).toBeLessThanOrEqual(1);
  });

  it('finds a topic by the client’s name for its page', () => {
    const c = create(CLIENT_MENU).componentInstance;

    c.search.set('fmea register');

    expect(c.sections().flatMap((s) => s.topics).map((t) => t.route)).toEqual(['/fmea']);
  });

  it('prints the client’s name with the built-in name in brackets', async () => {
    const c = create(CLIENT_MENU).componentInstance;

    await c.exportPdf();

    const sent: ManualExportRequest = manualPdf.calls.mostRecent().args[0];
    expect(sent.groups[0].title).toBe('Failure Analysis');
    expect(sent.groups[0].topics[0].title).toBe('FMEA Register (FMEA / HFMEA)');
    expect(sent.groups.flatMap((g) => g.topics).length).toBe(HELP_TOPICS.length);
  });
});
