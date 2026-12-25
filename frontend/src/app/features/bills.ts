import { Component, inject } from '@angular/core';
import { Api, ApiError } from '../core/api';
import { historyAction } from '../core/history';
import { I18n } from '../core/i18n';
import { ListState } from '../core/list-state';
import { Bill, PagedWithTotals } from '../core/models';
import { Session } from '../core/session';
import { LIST_UI } from '../ui';
import { Dialogs } from '../ui/dialog';
import { Action } from '../ui/list';
import { Toasts } from '../ui/toasts';
import { ApprovalDialog } from './home/approval';
import { ReceiptDialog } from './receipt';

@Component({
  selector: 'app-bills',
  imports: [LIST_UI],
  host: { class: 'page' },
  template: `
    <div class="toolbar">
      <app-search [list]="list" [label]="t(can('Bills.ViewAll') ? 'bill.search' : 'bill.search_own')" />
      <app-period [list]="list" />
      <label class="filter"><span>{{ t('bill.min') }}</span><input type="number" min="0" step="any" [value]="list.query()['minTotal'] ?? ''" (change)="list.set({ minTotal: $any($event.target).value })" /></label>
      <app-pick [list]="list" key="voided" [label]="t('status')" [options]="[{ value: false, label: t('bill.active') }, { value: true, label: t('bill.voided') }]" />
      <app-clear [list]="list" />
      <div class="end"><app-export [list]="list" name="bills" /></div>
    </div>
    @if (list.extra()?.totals?.length) { <div class="cards">@for (m of list.extra()!.totals; track m.currencyCode) { <div class="card stat"><small>{{ t('bill.sum', { count: i18n.number(m.count) }) }}</small><b>{{ i18n.money(m.total, m.currencyCode) }}</b></div> }</div> }
    <app-list [list]="list"><table>
      <thead><tr><th app-sort="serial" [list]="list">{{ t('bill.serial') }}</th><th app-sort="date" [list]="list">{{ t('date') }}</th><th app-sort="user" [list]="list">{{ t('user') }}</th><th class="num" app-sort="total" [list]="list">{{ t('total') }}</th><th>{{ t('payment') }}</th><th>{{ t('status') }}</th><th><span class="sr">{{ t('actions') }}</span></th></tr></thead>
      <tbody>@for (b of list.items(); track b.id) { <tr [class.off]="b.isVoided">
        <td><b>{{ b.number }}</b></td><td class="nowrap">{{ i18n.dateTime(b.atUtc) }}</td><td><bdi>{{ b.cashierName }}</bdi></td>
        <td class="num" [class.strike]="b.isVoided">{{ i18n.money(b.total, b.currencyCode) }}</td><td>{{ t('pay.' + b.paymentMethod) }}</td>
        <td>@if (b.isVoided) { <span class="pill bad">{{ t('bill.voided') }}</span> <small><bdi>{{ b.voidReason }}</bdi></small> } @else { <span class="pill good">{{ t('bill.active') }}</span> }
          @if (b.stockOverridden) { <span class="pill warn">{{ t('bill.override') }}</span> }</td>
        <td class="row-end"><button type="button" class="icon-btn" [attr.aria-label]="t('bill.print', { id: b.number })" (click)="open(b)"><app-icon name="print" /></button><app-actions [items]="actions(b)" [of]="t('bill.number', { id: b.number })" /></td></tr> }</tbody>
    </table></app-list>`,
})
export class BillsPage {
  private readonly api = inject(Api);
  private readonly dialogs = inject(Dialogs);
  private readonly toasts = inject(Toasts);
  private readonly history = historyAction();
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly can = inject(Session).can;
  readonly list = new ListState<Bill, PagedWithTotals<Bill>>('bills', { sortBy: 'date', sortDir: 'desc' });

  open(b: Bill) { return this.dialogs.open(ReceiptDialog, { id: b.id, number: b.number }); }
  actions(b: Bill): Action[] {
    return [this.history('Bill', b.id), { icon: 'void', label: 'void', danger: true, show: !b.isVoided, run: () => this.void(b) }];
  }

  /** A cashier gives the reason, then a manager signs for this one bill on the same screen. */
  async void(b: Bill) {
    const done = await this.dialogs.reason({
      title: 'void.title', message: 'void.message', args: { id: b.number, total: this.i18n.money(b.total, b.currencyCode) }, action: 'void', danger: true, askPrepared: true,
      save: async (reason, wasPrepared) => {
        let approvalToken: string | undefined;
        if (!this.can('Bills.Void')) {
          approvalToken = await this.dialogs.open<string>(ApprovalDialog, { action: 'Bills.Void', billId: b.id, billNumber: b.number });
          if (!approvalToken) throw new ApiError(403, 'approval.required');
        }
        await this.api.post(`bills/${b.id}/void`, { reason, wasPrepared, approvalToken });
      },
    });
    if (done) { this.toasts.show('void.done', 'good', { id: b.number }); await this.list.reload(); }
  }
}
