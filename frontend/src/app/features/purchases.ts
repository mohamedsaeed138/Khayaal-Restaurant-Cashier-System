import { DIALOG_DATA } from '@angular/cdk/dialog';
import { Component, computed, inject, signal } from '@angular/core';
import { Api } from '../core/api';
import { historyAction } from '../core/history';
import { I18n } from '../core/i18n';
import { ListState } from '../core/list-state';
import { loadAll } from '../core/load-all';
import { Material, PagedWithTotals, Purchase } from '../core/models';
import { FORM_UI, LIST_UI } from '../ui';
import { Dialogs } from '../ui/dialog';
import { Action } from '../ui/list';
import { Toasts } from '../ui/toasts';

@Component({
  selector: 'app-purchase-form',
  imports: [FORM_UI],
  template: `
    <app-dialog [heading]="t('purchase.add')" [save]="save" [blocked]="!material() || !(quantity()! > 0) || price() === null || price()! < 0">
      <app-field [label]="t('material')" name="rawMaterialId"><select name="material" [ngModel]="material()" (ngModelChange)="material.set($event)">@for (m of materials; track m.id) { <option [ngValue]="m.id">{{ m.name }}</option> }</select></app-field>
      <div class="pair">
        <app-field [label]="t('quantity') + (unit() ? ' (' + unit() + ')' : '')" name="quantity"><input name="quantity" type="number" inputmode="decimal" min="0" step="any" [ngModel]="quantity()" (ngModelChange)="quantity.set($event)" /></app-field>
        <app-field [label]="t('purchase.price')" name="unitPrice"><input name="price" type="number" inputmode="decimal" min="0" step="any" [ngModel]="price()" (ngModelChange)="price.set($event)" /></app-field>
      </div>
      <app-field [label]="t('notes')" [optional]="true" name="notes"><input name="notes" [ngModel]="notes()" (ngModelChange)="notes.set($event)" maxlength="200" autocomplete="off" /></app-field>
      <p><b>{{ t('total') }}: {{ i18n.money((quantity() ?? 0) * (price() ?? 0)) }}</b></p>
    </app-dialog>`,
})
export class PurchaseForm {
  private readonly api = inject(Api);
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly materials = inject<Material[]>(DIALOG_DATA);
  readonly material = signal<number | null>(null);
  readonly quantity = signal<number | null>(null);
  readonly price = signal<number | null>(null);
  readonly notes = signal('');
  readonly unit = computed(() => this.materials.find((m) => m.id === this.material())?.unit ?? '');
  readonly save = () => this.api.post('purchases', { rawMaterialId: this.material(), quantity: this.quantity(), unitPrice: this.price(), notes: this.notes() });
}

@Component({
  selector: 'app-purchases',
  imports: [LIST_UI],
  host: { class: 'page' },
  template: `
    <div class="toolbar">
      <app-search [list]="list" />
      <app-pick [list]="list" key="category" [label]="t('category')" [options]="categories()" />
      <app-period [list]="list" />
      <app-clear [list]="list" />
      <div class="end"><app-export [list]="list" name="purchases" /><button type="button" class="btn" (click)="add()"><app-icon name="plus" /> {{ t('purchase.add') }}</button></div>
    </div>
    @if (list.extra()?.totals?.length) { <div class="cards">@for (m of list.extra()!.totals; track m.currencyCode) { <div class="card stat"><small>{{ t('purchase.sum', { count: i18n.number(m.count) }) }}</small><b>{{ i18n.money(m.total, m.currencyCode) }}</b></div> }</div> }
    <app-list [list]="list"><table>
      <thead><tr><th app-sort="date" [list]="list">{{ t('date') }}</th><th app-sort="material" [list]="list">{{ t('material') }}</th><th>{{ t('category') }}</th><th class="num" app-sort="quantity" [list]="list">{{ t('quantity') }}</th><th class="num">{{ t('purchase.price') }}</th><th class="num" app-sort="total" [list]="list">{{ t('total') }}</th><th>{{ t('user') }}</th><th>{{ t('notes') }}</th><th><span class="sr">{{ t('actions') }}</span></th></tr></thead>
      <tbody>@for (p of list.items(); track p.id) { <tr [class.off]="p.isReversed">
        <td class="nowrap">{{ i18n.dateTime(p.atUtc) }}</td><td><b><bdi>{{ p.material }}</bdi></b></td><td><bdi>{{ p.category }}</bdi></td><td class="num">{{ i18n.number(p.quantity) }} <bdi>{{ p.unit }}</bdi></td>
        <td class="num">{{ i18n.money(p.unitPrice, p.currencyCode) }}</td><td class="num" [class.strike]="p.isReversed">{{ i18n.money(p.total, p.currencyCode) }}</td><td><bdi>{{ p.buyerName }}</bdi></td>
        <td>@if (p.isReversed) { <span class="pill bad">{{ t('purchase.reversed') }}</span> <small><bdi>{{ p.reversalReason }}</bdi></small> } <bdi>{{ p.notes }}</bdi></td>
        <td class="row-end"><app-actions [items]="actions(p)" [of]="p.material" /></td></tr> }</tbody>
    </table></app-list>`,
})
export class PurchasesPage {
  private readonly api = inject(Api);
  private readonly dialogs = inject(Dialogs);
  private readonly toasts = inject(Toasts);
  private readonly history = historyAction();
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly list = new ListState<Purchase, PagedWithTotals<Purchase>>('purchases', { sortBy: 'date', sortDir: 'desc' });
  readonly categories = signal<string[]>([]);
  constructor() { void this.api.get<string[]>('materials/categories').then((c) => this.categories.set(c)); }

  actions(p: Purchase): Action[] {
    return [this.history('Purchase', p.id), {
      icon: 'void', label: 'reverse', danger: true, show: !p.isReversed,
      run: () => this.after(this.dialogs.reason({ title: 'reverse.title', message: 'reverse.message', args: { name: p.material, quantity: this.i18n.number(p.quantity), unit: p.unit }, action: 'reverse', danger: true, save: (reason) => this.api.post(`purchases/${p.id}/reverse`, { reason }) })),
    }];
  }
  async add() { await this.after(this.dialogs.open(PurchaseForm, await loadAll<Material>(this.api, 'materials', { sortBy: 'name' }))); }
  private async after(done: Promise<unknown>) { if (await done) { this.toasts.show('saved'); await this.list.reload(); } }
}
