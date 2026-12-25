import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { I18n } from '../core/i18n';
import { ListState } from '../core/list-state';
import { AuditRow } from '../core/models';
import { LIST_UI } from '../ui';

const ACTIONS = ['Create', 'Update', 'Delete', 'Restore', 'Void', 'Reverse', 'Cancel', 'Approve', 'SignIn', 'SignOut', 'SignInFailed', 'LockedOut', 'ResetRequested'];
const TYPES = ['Bill', 'BillLine', 'Purchase', 'MenuItem', 'RawMaterial', 'RecipeLine', 'Booking', 'DiningTable', 'User', 'RestaurantSettings', 'Approval'];

@Component({
  selector: 'app-audit',
  imports: [LIST_UI, RouterLink],
  host: { class: 'page' },
  styles: `dl { margin: 0; display: grid; gap: 2px; } dl div { display: flex; flex-wrap: wrap; gap: 6px; } dt { font-weight: 600; } dd { margin: 0; overflow-wrap: anywhere; } dd app-icon { width: 1em; height: 1em; vertical-align: -2px; } del { color: var(--grey); } summary { cursor: pointer; min-height: 28px; } td { vertical-align: top; padding-block: 12px; }`,
  template: `
    <div class="toolbar">
      <app-search [list]="list" [label]="t('audit.search')" />
      <app-pick [list]="list" key="action" [label]="t('audit.action')" [options]="actions()" />
      <app-pick [list]="list" key="entityType" [label]="t('audit.record')" [options]="types()" />
      <app-period [list]="list" />
      @if (list.query()['entityId'] || list.query()['traceId']) { <button type="button" class="btn ghost" (click)="list.clear()"><app-icon name="close" /> {{ list.query()['entityId'] ? t('audit.one', { type: t('type.' + list.query()['entityType']), id: list.items()[0]?.billNumber ?? list.query()['entityId']! + '' }) : t('audit.request') }}</button> } @else { <app-clear [list]="list" /> }
    </div>
    <app-list [list]="list"><table>
      <thead><tr><th app-sort="date" [list]="list">{{ t('date') }}</th><th>{{ t('user') }}</th><th>{{ t('audit.action') }}</th><th>{{ t('audit.record') }}</th><th>{{ t('audit.changes') }}</th><th>{{ t('details') }}</th></tr></thead>
      <tbody>@for (a of list.items(); track a.id) { <tr>
        <td class="nowrap">{{ i18n.dateTime(a.atUtc) }}</td><td><bdi>{{ a.userName ?? '—' }}</bdi> @if (a.approvedBy) { <br /><small>{{ t('audit.approved', { name: a.approvedBy }) }}</small> }</td>
        <td><span class="pill" [class.bad]="bad.has(a.action)" [class.good]="a.action === 'Create' || a.action === 'Restore'">{{ t('action.' + a.action) }}</span></td><td class="nowrap">{{ t('type.' + a.entityType) }} <bdi>{{ a.billNumber ?? a.entityId }}</bdi></td>
        <td>@if (a.details.length) { <details [open]="a.details.length <= 3"><summary>{{ t('audit.fields', { count: a.details.length }) }}</summary>
          <dl>@for (d of a.details; track $index) { <div><dt dir="ltr">{{ d.field }}</dt><dd>@if (d.oldValue !== null) { <del><bdi>{{ d.oldValue }}</bdi></del> <app-icon name="next" /> } <bdi>{{ d.newValue ?? '—' }}</bdi></dd></div> }</dl></details> }</td>
        <td><small dir="ltr">{{ a.ipAddress }}</small><br />@if (a.traceId) { <a routerLink="/logs" [queryParams]="{ search: a.traceId }">{{ t('audit.logs') }}</a> }</td></tr> }</tbody>
    </table></app-list>`,
})
export class AuditPage {
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly list = new ListState<AuditRow>('audit', { sortBy: 'date', sortDir: 'desc' }, inject(ActivatedRoute).snapshot.queryParams);
  readonly bad = new Set(['Delete', 'Void', 'Reverse', 'Cancel', 'SignInFailed', 'LockedOut']);
  readonly actions = () => ACTIONS.map((value) => ({ value, label: this.t('action.' + value) }));
  readonly types = () => TYPES.map((value) => ({ value, label: this.t('type.' + value) }));
}
