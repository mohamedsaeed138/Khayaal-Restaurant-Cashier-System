import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { I18n } from '../core/i18n';
import { ListState } from '../core/list-state';
import { LogRow } from '../core/models';
import { LIST_UI } from '../ui';

@Component({
  selector: 'app-logs',
  imports: [LIST_UI, RouterLink],
  host: { class: 'page' },
  styles: `td { vertical-align: top; padding-block: 12px; } .message { overflow-wrap: anywhere; min-width: 280px; } pre { max-height: 340px; overflow: auto; margin: 6px 0; padding: 12px; background: var(--bg); border-radius: 8px; font-size: .82rem; white-space: pre-wrap; } summary { cursor: pointer; min-height: 28px; }`,
  template: `
    <div class="toolbar">
      <app-search [list]="list" [label]="t('logs.search')" />
      <app-pick [list]="list" key="level" [label]="t('logs.level')" [options]="levels()" />
      <app-period [list]="list" />
      <app-clear [list]="list" />
      <div class="end"><button type="button" class="btn ghost" (click)="list.reload()"><app-icon name="restore" /> {{ t('refresh') }}</button></div>
    </div>
    <app-list [list]="list"><table>
      <thead><tr><th>{{ t('date') }}</th><th>{{ t('logs.level') }}</th><th>{{ t('logs.message') }}</th><th>{{ t('user') }}</th><th>{{ t('details') }}</th></tr></thead>
      <tbody>@for (l of list.items(); track $index) { <tr><td class="nowrap">{{ i18n.dateTime(l.atUtc) }}</td>
        <td><span class="pill" [class.bad]="l.level === 'Error' || l.level === 'Fatal'" [class.warn]="l.level === 'Warning'">{{ t('level.' + l.level) }}</span></td>
        <td class="message" dir="ltr">{{ l.message }} <details><summary>{{ t('details') }}</summary><pre>{{ all(l) }}</pre></details></td><td><bdi>{{ l.user }}</bdi></td>
        <td>@if (l.traceId) { <a routerLink="/audit" [queryParams]="{ traceId: l.traceId }">{{ t('logs.audit') }}</a><br /><small dir="ltr">{{ l.traceId.slice(0, 8).toUpperCase() }}</small> }</td></tr> }</tbody>
    </table></app-list>`,
})
export class LogsPage {
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly list = new ListState<LogRow>('logs', {}, inject(ActivatedRoute).snapshot.queryParams);
  readonly levels = () => ['Information', 'Warning', 'Error', 'Fatal'].map((value) => ({ value, label: this.t('level.' + value) }));
  readonly all = (l: LogRow) => [l.source, ...Object.entries(l.properties).map(([k, v]) => `${k}: ${v}`), l.exception].filter(Boolean).join('\n');
}
