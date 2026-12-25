import { DIALOG_DATA, DialogRef } from '@angular/cdk/dialog';
import { Component, ElementRef, Injector, afterNextRender, computed, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, ApiError } from '../../core/api';
import { historyAction } from '../../core/history';
import { I18n } from '../../core/i18n';
import { loadAll } from '../../core/load-all';
import { MenuItem, Shortage } from '../../core/models';
import { photoUrl } from '../../core/photo';
import { DEVICE, Session, read } from '../../core/session';
import { FORM_UI, LIST_UI } from '../../ui';
import { Dialogs } from '../../ui/dialog';
import { Action } from '../../ui/list';
import { Toasts } from '../../ui/toasts';
import { ReceiptDialog } from '../receipt';
import { ApprovalDialog } from './approval';
import { cashChoices } from './cash';
import { ItemForm } from './item-form';
import { Order } from './order';

@Component({
  selector: 'app-shortage',
  imports: [FORM_UI],
  template: `
    <app-dialog [heading]="t('stock.short.title')" [action]="t(canOverride ? 'stock.short.override' : 'stock.short.ask')" [danger]="true" [save]="save">
      <p>{{ t(canOverride ? 'stock.short.owner' : 'stock.short.cashier') }}</p>
      <table><thead><tr><th>{{ t('material') }}</th><th class="num">{{ t('stock.needed') }}</th><th class="num">{{ t('stock.available') }}</th></tr></thead>
        <tbody>@for (s of items; track s.materialId) { <tr><td><bdi>{{ s.material }}</bdi></td><td class="num">{{ i18n.number(s.needed) }} {{ s.unit }}</td><td class="num">{{ i18n.number(s.available) }} {{ s.unit }}</td></tr> }</tbody></table>
    </app-dialog>`,
})
export class ShortageDialog {
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly canOverride = inject(Session).can('Bills.StockOverride');
  readonly items = inject<Shortage[]>(DIALOG_DATA);
  readonly ref = inject(DialogRef);
  readonly save = async () => true;
}

/** The till: the menu on one side, the order on the other, as in the original. */
@Component({
  selector: 'app-home',
  imports: [LIST_UI, FormsModule],
  providers: [Order],
  templateUrl: './home.html',
  styleUrls: ['./order.css', './home.css'],
})
export class HomePage {
  private readonly api = inject(Api);
  private readonly dialogs = inject(Dialogs);
  private readonly toasts = inject(Toasts);
  private readonly history = historyAction();
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly can = inject(Session).can;
  readonly order = inject(Order);
  readonly loading = signal(true);
  readonly error = signal(false);
  readonly deleted = signal<MenuItem[] | null>(null);
  readonly search = signal('');
  readonly category = signal('');
  readonly panel = signal(false);
  readonly method = signal<'Cash' | 'Card'>('Cash');
  readonly cash = signal<number | null>(null);
  readonly saving = signal(false);

  readonly categories = computed(() => [...new Set(this.order.menu().map((i) => i.category))]);
  readonly counts = computed(() => (this.deleted() ?? this.order.menu()).reduce((all, i) => all.set(i.category, (all.get(i.category) ?? 0) + 1), new Map<string, number>()));
  readonly notes = computed(() => cashChoices(this.order.total()));
  readonly shown = computed(() => {
    const text = this.search().trim().toLocaleLowerCase(), category = this.category();
    return (this.deleted() ?? this.order.menu()).filter((i) => (!category || i.category === category) && (!text || i.name.toLocaleLowerCase().includes(text)));
  });
  readonly change = computed(() => (this.method() === 'Cash' && this.cash() !== null ? this.cash()! - this.order.total() : null));

  constructor() {
    // The last menu shows at once, and is all there is without a connection.
    const kept = read<MenuItem[]>(DEVICE.menu);
    if (kept) { this.order.menu.set(kept); this.loading.set(false); }
    void this.load();
    // An emptied order, perhaps saved in another window, must not leave its cash for the next customer.
    effect(() => { if (!this.order.count()) { this.cash.set(null); this.method.set('Cash'); } });
  }

  async load() {
    this.error.set(false);
    try {
      const menu = await loadAll<MenuItem>(this.api, 'menu', { sortBy: 'category' });
      this.order.menu.set(menu);
      localStorage.setItem(DEVICE.menu, JSON.stringify(menu));
      if (this.order.prune()) this.toasts.show('order.pruned', 'bad');
      if (!this.categories().includes(this.category())) this.category.set('');
      if (this.deleted()) this.deleted.set(await loadAll<MenuItem>(this.api, 'menu', { deleted: true }));
    } catch (e) {
      if (!(e instanceof ApiError)) throw e;
      this.error.set(!this.order.menu().length);
    } finally { this.loading.set(false); }
  }

  async showDeleted(on: boolean) { this.deleted.set(on ? await loadAll<MenuItem>(this.api, 'menu', { deleted: true }) : null); }
  readonly image = photoUrl;

  /** Adds one from the menu, and shows its line when the order is longer than the panel. */
  add(item: MenuItem) {
    this.order.add(item.id);
    afterNextRender(() => this.host.nativeElement.querySelector(`[data-line="${item.id}"]`)?.scrollIntoView({ block: 'nearest' }), { injector: this.injector });
  }

  actions(item: MenuItem): Action[] {
    const manage = this.can('Menu.Manage') && !item.isDeleted;
    return [
      { icon: 'edit', label: 'edit', run: () => this.edit(item), show: manage },
      this.history('MenuItem', item.id),
      { icon: 'restore', label: 'restore', run: () => this.restore(item), show: item.isDeleted && this.can('Data.Restore') },
      { icon: 'trash', label: 'archive', danger: true, run: () => this.archive(item), show: manage },
    ];
  }

  async edit(item?: MenuItem) { if (await this.dialogs.open(ItemForm, { item, categories: this.categories() })) { this.toasts.show('saved'); await this.load(); } }
  async archive(item: MenuItem) {
    if (!(await this.dialogs.confirm({ title: 'archive.title', message: 'menu.archive.message', args: { name: item.name }, action: 'archive', danger: true, save: () => this.api.delete(`menu/${item.id}`) }))) return;
    this.toasts.show('archived');
    await this.load();
  }
  async restore(item: MenuItem) { await this.api.post(`menu/${item.id}/restore`); this.toasts.show('restored'); await this.load(); }

  async clear() { if (await this.dialogs.confirm({ title: 'order.clear', message: 'order.clear.message', action: 'order.clear', danger: true })) this.reset(); }

  /** Saving is safe to repeat: the order's key makes the server answer with the first bill. */
  async pay(print: boolean, extra: { overrideStock?: boolean; approvalToken?: string } = {}): Promise<void> {
    if (this.saving() || !this.order.count()) return;
    this.saving.set(true);
    const draft = this.order.draft();
    let retry: typeof extra | null = null;
    try {
      const { id, number } = await this.api.post<{ id: number; number: number }>('bills', {
        order: draft, expectedTotal: this.order.total(), paymentMethod: this.method(), cashReceived: this.method() === 'Cash' ? this.cash() : null, overrideStock: false, ...extra,
      });
      this.reset();
      this.toasts.show('order.saved', 'good', { id: number });
      if (print) void this.dialogs.open(ReceiptDialog, { id, number, print: true });
    } catch (e) {
      if (!(e instanceof ApiError)) throw e;
      retry = await this.explain(e, draft);
    } finally { this.saving.set(false); }
    if (retry) await this.pay(print, retry);
  }

  private async explain(e: ApiError, draft: ReturnType<Order['draft']>) {
    switch (e.code) {
      case 'order.not_enough_stock':
        if (!(await this.dialogs.open(ShortageDialog, e.data))) return null;
        if (this.can('Bills.StockOverride')) return { overrideStock: true };
        const token = await this.dialogs.open<string>(ApprovalDialog, { action: 'Bills.StockOverride', order: draft });
        return token ? { approvalToken: token } : null;
      case 'order.already_saved':
        if (await this.dialogs.confirm({ title: 'order.already.title', message: 'order.already.message', args: { id: (e.data as { number: number }).number }, action: 'order.already.action' })) this.reset();
        else this.order.renewKey();
        return null;
      case 'order.key_used': this.order.renewKey(); break;
      case 'order.price_changed': case 'order.item_unavailable': await this.load(); break;
      case 'offline': this.toasts.show('order.offline', 'bad'); return null;
    }
    this.toasts.error(e);
    return null;
  }

  private reset() { this.order.clear(); this.cash.set(null); this.method.set('Cash'); this.panel.set(false); }
}
