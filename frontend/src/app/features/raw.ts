import { DIALOG_DATA } from '@angular/cdk/dialog';
import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { Api } from '../core/api';
import { historyAction } from '../core/history';
import { I18n } from '../core/i18n';
import { ListState } from '../core/list-state';
import { Material, Movement } from '../core/models';
import { Session } from '../core/session';
import { FORM_UI, LIST_UI } from '../ui';
import { Dialogs } from '../ui/dialog';
import { Action } from '../ui/list';
import { Toasts } from '../ui/toasts';

@Component({
  selector: 'app-material-form',
  imports: [FORM_UI],
  template: `
    <app-dialog [heading]="t(data.item ? 'material.edit' : 'material.add')" [save]="save" [blocked]="!name().trim() || !category().trim() || !unit().trim()">
      <app-field [label]="t('name')" name="name"><input name="name" [ngModel]="name()" (ngModelChange)="name.set($event)" maxlength="50" autocomplete="off" /></app-field>
      <app-field [label]="t('category')" name="category"><input name="category" list="material-categories" [ngModel]="category()" (ngModelChange)="category.set($event)" maxlength="50" autocomplete="off" /></app-field>
      <datalist id="material-categories">@for (c of data.categories; track c) { <option [value]="c"></option> }</datalist>
      <div class="pair">
        <app-field [label]="t('unit')" name="unit" [hint]="t('unit.hint')"><input name="unit" [ngModel]="unit()" (ngModelChange)="unit.set($event)" maxlength="20" autocomplete="off" /></app-field>
        <app-field [label]="t('stock.limit')" name="lowStockThreshold" [hint]="t('stock.limit.hint')"><input name="limit" type="number" inputmode="decimal" min="0" step="any" [ngModel]="limit()" (ngModelChange)="limit.set($event)" /></app-field>
      </div>
      @if (!data.item) { <small>{{ t('material.add.hint') }}</small> }
    </app-dialog>`,
})
export class MaterialForm {
  private readonly api = inject(Api);
  readonly t = inject(I18n).t;
  readonly data = inject<{ item?: Material; categories: string[] }>(DIALOG_DATA);
  readonly name = signal(this.data.item?.name ?? '');
  readonly category = signal(this.data.item?.category ?? '');
  readonly unit = signal(this.data.item?.unit ?? 'kg');
  readonly limit = signal<number | null>(this.data.item?.lowStockThreshold ?? 0);
  readonly save = () => {
    const body = { name: this.name(), category: this.category(), unit: this.unit(), lowStockThreshold: this.limit() ?? 0 };
    return this.data.item ? this.api.put(`materials/${this.data.item.id}`, body) : this.api.post('materials', body);
  };
}

@Component({
  selector: 'app-adjust-form',
  imports: [FORM_UI],
  template: `
    <app-dialog [heading]="t('stock.adjust.title', { name: item.name })" [save]="save" [blocked]="quantity() === null || quantity()! < 0 || !reason().trim()">
      <p>{{ t('stock.adjust.message', { quantity: i18n.number(item.quantity), unit: item.unit }) }}</p>
      <app-field [label]="t('stock.counted') + ' (' + item.unit + ')'" name="newQuantity"><input name="quantity" type="number" inputmode="decimal" min="0" step="any" [ngModel]="quantity()" (ngModelChange)="quantity.set($event)" /></app-field>
      <app-field [label]="t('reason')" name="reason"><input name="reason" list="adjust-reasons" [ngModel]="reason()" (ngModelChange)="reason.set($event)" maxlength="200" autocomplete="off" /></app-field>
      <datalist id="adjust-reasons">@for (r of ['stock.reason.count', 'stock.reason.spoiled', 'stock.reason.spilled']; track r) { <option [value]="t(r)"></option> }</datalist>
    </app-dialog>`,
})
export class AdjustForm {
  private readonly api = inject(Api);
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly item = inject<Material>(DIALOG_DATA);
  readonly quantity = signal<number | null>(null);
  readonly reason = signal('');
  readonly save = () => this.api.post(`materials/${this.item.id}/adjust`, { newQuantity: this.quantity(), reason: this.reason() });
}

@Component({
  selector: 'app-movements',
  imports: [FORM_UI, LIST_UI],
  template: `
    <app-dialog [heading]="t('stock.history.title', { name: item.name })" [wide]="true">
      <div class="toolbar"><app-pick [list]="list" key="type" [label]="t('type')" [options]="types()" /><app-period [list]="list" /></div>
      <app-list [list]="list"><table>
        <thead><tr><th app-sort="date" [list]="list">{{ t('date') }}</th><th>{{ t('type') }}</th><th class="num">{{ t('stock.change') }}</th><th class="num">{{ t('stock.balance') }}</th><th>{{ t('user') }}</th><th>{{ t('details') }}</th></tr></thead>
        <tbody>@for (m of list.items(); track m.id) { <tr>
          <td class="nowrap">{{ i18n.dateTime(m.atUtc) }}</td><td>{{ t('move.' + m.type) }}</td>
          <td class="num" dir="ltr">{{ m.change > 0 ? '+' : '' }}{{ i18n.number(m.change) }}</td><td class="num">{{ i18n.number(m.balanceAfter) }}</td>
          <td><bdi>{{ m.userName }}</bdi></td><td>@if (m.billNumber) { {{ t('bill.number', { id: m.billNumber }) }} } <bdi>{{ m.reason }}</bdi></td></tr> }</tbody>
      </table></app-list>
    </app-dialog>`,
})
export class MovementsDialog {
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly item = inject<Material>(DIALOG_DATA);
  readonly list = new ListState<Movement>('stock-movements', { materialId: this.item.id });
  readonly types = () => ['Sale', 'VoidReturn', 'Waste', 'Purchase', 'PurchaseReversal', 'Adjustment'].map((value) => ({ value, label: this.t('move.' + value) }));
}

@Component({
  selector: 'app-raw',
  imports: [LIST_UI],
  host: { class: 'page' },
  template: `
    <div class="toolbar">
      <app-search [list]="list" />
      <app-pick [list]="list" key="category" [label]="t('category')" [options]="categories()" />
      <label class="filter"><span>{{ t('stock.max') }}</span><input type="number" min="0" step="any" [value]="list.query()['maxQuantity'] ?? ''" (change)="list.set({ maxQuantity: $any($event.target).value })" /></label>
      <label class="check"><input type="checkbox" [checked]="!!list.query()['lowOnly']" (change)="list.set({ lowOnly: $any($event.target).checked || undefined })" /> {{ t('stock.low_only') }}</label>
      <app-deleted [list]="list" />
      <app-clear [list]="list" />
      <div class="end"><app-export [list]="list" name="materials" />
        @if (can('Materials.Manage')) { <button type="button" class="btn" (click)="edit()"><app-icon name="plus" /> {{ t('material.add') }}</button> }</div>
    </div>
    <app-list [list]="list"><table>
      <thead><tr><th app-sort="name" [list]="list">{{ t('name') }}</th><th app-sort="category" [list]="list">{{ t('category') }}</th><th class="num" app-sort="quantity" [list]="list">{{ t('quantity') }}</th><th>{{ t('unit') }}</th><th class="num">{{ t('stock.limit') }}</th><th>{{ t('status') }}</th><th><span class="sr">{{ t('actions') }}</span></th></tr></thead>
      <tbody>@for (m of list.items(); track m.id) { <tr>
        <td><b><bdi>{{ m.name }}</bdi></b></td><td><bdi>{{ m.category }}</bdi></td><td class="num">{{ i18n.number(m.quantity) }}</td><td><bdi>{{ m.unit }}</bdi></td><td class="num">{{ i18n.number(m.lowStockThreshold) }}</td>
        <td><span class="pill" [class.bad]="m.quantity <= 0" [class.warn]="m.isLow && m.quantity > 0" [class.good]="!m.isLow">{{ t(m.quantity <= 0 ? 'stock.out' : m.isLow ? 'stock.low' : 'stock.ok') }}</span></td>
        <td class="row-end"><app-actions [items]="actions(m)" [of]="m.name" /></td></tr> }</tbody>
    </table></app-list>`,
})
export class RawPage {
  private readonly api = inject(Api);
  private readonly dialogs = inject(Dialogs);
  private readonly toasts = inject(Toasts);
  private readonly history = historyAction();
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly can = inject(Session).can;
  readonly list = new ListState<Material>('materials', { sortBy: 'name' }, inject(ActivatedRoute).snapshot.queryParams);
  readonly categories = signal<string[]>([]);
  constructor() { void this.loadCategories(); }

  actions(m: Material): Action[] {
    const manage = this.can('Materials.Manage') && !m.isDeleted;
    return [
      { icon: 'stock', label: 'stock.adjust', run: () => this.after(this.dialogs.open(AdjustForm, m)), show: this.can('Stock.Manage') && !m.isDeleted },
      { icon: 'logs', label: 'stock.history', run: () => this.dialogs.open(MovementsDialog, m), show: this.can('Stock.Manage') },
      { icon: 'edit', label: 'edit', run: () => this.edit(m), show: manage },
      this.history('RawMaterial', m.id),
      { icon: 'restore', label: 'restore', run: () => this.after(this.api.post(`materials/${m.id}/restore`).then(() => true)), show: m.isDeleted && this.can('Data.Restore') },
      { icon: 'trash', label: 'archive', danger: true, show: manage, run: () => this.after(this.dialogs.confirm({ title: 'archive.title', message: 'material.archive.message', args: { name: m.name }, action: 'archive', danger: true, save: () => this.api.delete(`materials/${m.id}`) })) },
    ];
  }
  edit(item?: Material) { return this.after(this.dialogs.open(MaterialForm, { item, categories: this.categories() })); }
  private async after(done: Promise<unknown>) { if (await done) { this.toasts.show('saved'); await Promise.all([this.list.reload(), this.loadCategories()]); } }
  private async loadCategories() { this.categories.set(await this.api.get<string[]>('materials/categories')); }
}
