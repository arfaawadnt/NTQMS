import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { NavigationService } from '../../core/navigation.service';
import { PageHeaderComponent } from './page-header.component';

describe('PageHeaderComponent', () => {
  const names = signal<Record<string, string>>({});

  async function headingAt(url: string): Promise<string> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '**', children: [] }]),
        { provide: NavigationService, useValue: { clientPageName: (path: string) => names()[path] ?? null } },
      ],
    });
    await TestBed.inject(Router).navigateByUrl(url);
    const fixture = TestBed.createComponent(PageHeaderComponent);
    fixture.componentRef.setInput('title', 'Passed title');
    fixture.detectChanges();
    return fixture.nativeElement.querySelector('h1').textContent.trim();
  }

  beforeEach(() => names.set({ '/fmea': 'FMEA Register' }));

  it('shows the client’s name on the page’s own route', async () => {
    expect(await headingAt('/fmea?status=open')).toBe('FMEA Register');
  });

  it('keeps the passed title on a record route under the page', async () => {
    expect(await headingAt('/fmea/42')).toBe('Passed title');
  });

  it('keeps the passed title when the client has not renamed the page', async () => {
    expect(await headingAt('/risks')).toBe('Passed title');
  });
});
