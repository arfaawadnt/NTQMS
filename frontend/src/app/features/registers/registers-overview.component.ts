import { ChangeDetectionStrategy, Component, OnInit, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { RegistersFacade } from './registers.facade';
import { I18nService } from '../../core/i18n.service';
import { NavigationService } from '../../core/navigation.service';
import { RegisterSummary } from '../../core/models';
import { PageHeaderComponent } from '../../shared/ui/page-header.component';
import { ListStat, ListStatsComponent } from '../../shared/ui/list-stats.component';

/** Every register the client has, with how many records each holds and how many are still open. */
@Component({
    selector: 'qams-registers-overview',
    changeDetection: ChangeDetectionStrategy.OnPush,
    imports: [RouterLink, PageHeaderComponent, ListStatsComponent],
    template: `
    <qams-page-header [title]="i18n.t('reg.title')" [subtitle]="i18n.t('reg.subtitle')" />

    <qams-list-stats [stats]="stats()" ratioFromFirst />

    @if (facade.error()) { <div class="error">{{ facade.error() }}</div> }

    @if (facade.loading() && facade.registers().length === 0) {
      <p class="muted">{{ i18n.t('common.loading') }}</p>
    } @else {
      <div class="card">
        <table>
          <thead><tr>
            <th>{{ i18n.t('reg.register') }}</th><th>{{ i18n.t('reg.prefix') }}</th>
            <th class="num">{{ i18n.t('stat.open') }}</th><th class="num">{{ i18n.t('stat.total') }}</th>
          </tr></thead>
          <tbody>
            @for (r of facade.registers(); track r.code) {
              <tr>
                <td>
                  <a [routerLink]="['/registers', r.code]">{{ name(r) }}</a>
                  @if (r.confidential) { <span class="pill">{{ i18n.t('reg.confidential') }}</span> }
                </td>
                <td><span class="code">{{ r.refPrefix }}</span></td>
                <td class="num">{{ r.openRecords }}</td>
                <td class="num">{{ r.totalRecords }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    }
  `,
    styles: [`
    .num { text-align: end; }
  `]
})
export class RegistersOverviewComponent implements OnInit {
  readonly facade = inject(RegistersFacade);
  readonly i18n = inject(I18nService);
  private readonly navigation = inject(NavigationService);

  readonly stats = computed<ListStat[]>(() => {
    const all = this.facade.registers();
    return [
      { label: this.i18n.t('reg.stat.records'), value: all.reduce((n, r) => n + r.totalRecords, 0), tone: 'slate' },
      { label: this.i18n.t('stat.open'), value: all.reduce((n, r) => n + r.openRecords, 0), tone: 'blue' },
    ];
  });

  ngOnInit(): void {
    void this.facade.loadRegisters();
  }

  /** The register's name as the client's menu shows it, else its built-in name. */
  name(register: RegisterSummary): string {
    return this.navigation.clientPageName(`/registers/${register.code}`) ?? this.i18n.label(register.name, null);
  }
}
