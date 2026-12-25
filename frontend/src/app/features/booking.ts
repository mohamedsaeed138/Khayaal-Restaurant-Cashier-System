import { DIALOG_DATA } from '@angular/cdk/dialog';
import { Component, computed, inject, signal } from '@angular/core';
import { Api } from '../core/api';
import { historyAction } from '../core/history';
import { I18n } from '../core/i18n';
import { ListState } from '../core/list-state';
import { loadAll } from '../core/load-all';
import { Booking, DiningTable } from '../core/models';
import { Session } from '../core/session';
import { FORM_UI, LIST_UI } from '../ui';
import { Dialogs } from '../ui/dialog';
import { Action, periodRange } from '../ui/list';
import { Toasts } from '../ui/toasts';

/** The value a datetime-local input shows, in the till's own time. */
export function localInput(date: Date) {
  return new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 16);
}

@Component({
  selector: 'app-booking-form',
  imports: [FORM_UI],
  template: `
    <app-dialog [heading]="t(data.booking ? 'booking.edit' : 'booking.add')" [save]="save" [blocked]="!customer().trim() || !table() || !start() || !end() || end() <= start()">
      <app-field [label]="t('booking.customer')" name="customerName"><input name="customer" [ngModel]="customer()" (ngModelChange)="customer.set($event)" maxlength="50" autocomplete="off" /></app-field>
      <app-field [label]="t('booking.table')" name="tableId"><select name="table" [ngModel]="table()" (ngModelChange)="table.set($event)">@for (x of data.tables; track x.id) { <option [ngValue]="x.id">{{ t('table.number', { n: x.number }) }}</option> }</select></app-field>
      <div class="pair">
        <app-field [label]="t('from')" name="start"><input name="start" type="datetime-local" [ngModel]="start()" (ngModelChange)="move($event)" /></app-field>
        <app-field [label]="t('to')" name="end"><input name="end" type="datetime-local" [min]="start()" [ngModel]="end()" (ngModelChange)="end.set($event)" /></app-field>
      </div>
      @if (end() && end() <= start()) { <small class="field-error" role="alert">{{ t('invalid.EndAfterStart') }}</small> }
      <app-field [label]="t('notes')" [optional]="true" name="notes"><input name="notes" [ngModel]="notes()" (ngModelChange)="notes.set($event)" maxlength="200" autocomplete="off" /></app-field>
    </app-dialog>`,
})
export class BookingForm {
  private readonly api = inject(Api);
  readonly t = inject(I18n).t;
  readonly data = inject<{ booking?: Booking; tables: DiningTable[]; table?: number }>(DIALOG_DATA);
  private readonly hour = new Date(Math.ceil(Date.now() / 3_600_000) * 3_600_000);
  readonly customer = signal(this.data.booking?.customerName ?? '');
  readonly table = signal(this.data.booking?.tableId ?? this.data.table ?? this.data.tables[0]?.id);
  readonly start = signal(localInput(this.data.booking ? new Date(this.data.booking.startUtc) : this.hour));
  readonly end = signal(localInput(this.data.booking ? new Date(this.data.booking.endUtc) : new Date(this.hour.getTime() + 2 * 3_600_000)));
  readonly notes = signal(this.data.booking?.notes ?? '');

  /** Moving the start keeps the length of the booking. */
  move(start: string) {
    const length = new Date(this.end()).getTime() - new Date(this.start()).getTime();
    this.start.set(start);
    if (start && length > 0) this.end.set(localInput(new Date(new Date(start).getTime() + length)));
  }

  readonly save = () => {
    // An untouched start keeps its exact original time.
    const exact = (text: string, original?: string) => (original && localInput(new Date(original)) === text ? original : new Date(text).toISOString());
    const b = this.data.booking;
    const body = { tableId: this.table(), customerName: this.customer(), start: exact(this.start(), b?.startUtc), end: exact(this.end(), b?.endUtc), notes: this.notes(), version: b?.version };
    return b ? this.api.put(`bookings/${b.id}`, body) : this.api.post('bookings', body);
  };
}

@Component({
  selector: 'app-booking',
  imports: [LIST_UI],
  host: { class: 'page' },
  styles: `
    .tables { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(186px, 48%), 1fr)); gap: 10px; }
    .table { position: relative; overflow: hidden; background: var(--card); border-radius: 12px; box-shadow: var(--lift); --state: var(--good); }
    .table::before { content: ''; position: absolute; inset-block: 0; inset-inline-start: 0; width: 4px; background: var(--state); }
    .table.next { --state: var(--warn); } .table.busy { --state: var(--coral); } .table.gone { --state: var(--line); }
    .table:hover { background: var(--hover); } .table.on { background: var(--tint); box-shadow: 0 0 0 2px var(--coral); }
    .table > button { display: grid; justify-items: start; align-content: start; gap: 4px; width: 100%; min-height: 72px; padding: 9px 16px; border: 0; background: none; text-align: start; border-radius: 12px; }
    .table app-actions { position: absolute; inset-block-start: 4px; inset-inline-end: 4px; }`,
  template: `
    <div class="toolbar"><h2>{{ t('tables') }}</h2><div class="end">
      @if (can('Data.Restore')) { <label class="check"><input type="checkbox" [checked]="showDeleted()" (change)="showDeleted.set($any($event.target).checked); loadTables()" /> {{ t('deleted.show') }}</label> }
      @if (can('Tables.Manage')) { <button type="button" class="btn ghost" (click)="addTable()"><app-icon name="plus" /> {{ t('table.add') }}</button> }
      <button type="button" class="btn" [disabled]="!live().length" (click)="edit()"><app-icon name="plus" /> {{ t('booking.add') }}</button></div></div>
    <div class="tables">
      @for (x of tables(); track x.id) {
        <div class="table" [class]="x.isDeleted ? 'gone' : state(x.id) ? (state(x.id)!.now ? 'busy' : 'next') : ''" [class.on]="list.query()['tableId'] === x.id">
          <button type="button" [disabled]="x.isDeleted" [attr.aria-pressed]="list.query()['tableId'] === x.id" (click)="list.set({ tableId: list.query()['tableId'] === x.id ? undefined : x.id })">
            <b>{{ t('table.number', { n: x.number }) }}</b>
            @if (x.isDeleted) { <span class="pill">{{ t('deleted') }}</span> }
            @else if (state(x.id); as s) { <span class="pill" [class.bad]="s.now" [class.warn]="!s.now">{{ s.now ? t('table.busy', { time: i18n.time(s.at) }) : t('table.next', { time: i18n.time(s.at) }) }}</span> }
            @else { <span class="pill good">{{ t('table.free') }}</span> }
          </button>
          <app-actions [items]="tableActions(x)" [of]="t('table.number', { n: x.number })" />
        </div>
      } @empty { <p>{{ t('table.none') }}</p> }
    </div>
    <div class="toolbar">
      <app-search [list]="list" [label]="t('booking.search')" />
      <app-pick [list]="list" key="tableId" [label]="t('booking.table')" [options]="tableChoices()" />
      <app-period [list]="list" [future]="true" initial="upcoming" />
      <app-pick [list]="list" key="cancelled" [label]="t('status')" [options]="[{ value: false, label: t('booking.active') }, { value: true, label: t('booking.cancelled') }]" />
      <app-clear [list]="list" />
      <div class="end"><app-export [list]="list" name="bookings" /></div>
    </div>
    <app-list [list]="list"><table>
      <thead><tr><th app-sort="table" [list]="list">{{ t('booking.table') }}</th><th app-sort="name" [list]="list">{{ t('booking.customer') }}</th><th app-sort="start" [list]="list">{{ t('from') }}</th><th app-sort="end" [list]="list">{{ t('to') }}</th><th>{{ t('notes') }}</th><th>{{ t('status') }}</th><th><span class="sr">{{ t('actions') }}</span></th></tr></thead>
      <tbody>@for (b of list.items(); track b.id) { <tr [class.off]="b.isCancelled"><td><b>{{ b.tableNumber }}</b></td><td><bdi>{{ b.customerName }}</bdi></td><td class="nowrap">{{ i18n.dateTime(b.startUtc) }}</td><td class="nowrap">{{ i18n.dateTime(b.endUtc) }}</td><td><bdi>{{ b.notes }}</bdi></td>
        <td><span class="pill" [class.bad]="b.isCancelled" [class.good]="!b.isCancelled">{{ t(b.isCancelled ? 'booking.cancelled' : 'booking.active') }}</span></td><td class="row-end"><app-actions [items]="actions(b)" [of]="b.customerName" /></td></tr> }</tbody>
    </table></app-list>`,
})
export class BookingPage {
  private readonly api = inject(Api);
  private readonly dialogs = inject(Dialogs);
  private readonly toasts = inject(Toasts);
  private readonly history = historyAction();
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly can = inject(Session).can;
  readonly list = new ListState<Booking>('bookings', { sortBy: 'start', ...periodRange('upcoming') });
  readonly tables = signal<DiningTable[]>([]);
  readonly live = computed(() => this.tables().filter((x) => !x.isDeleted));
  readonly tableChoices = computed(() => this.live().map((x) => ({ value: x.id, label: this.t('table.number', { n: x.number }) })));
  readonly showDeleted = signal(false);
  private readonly today = signal<Booking[]>([]);

  constructor() { void this.loadTables(); }

  /** Busy until, or booked later today. */
  state(tableId: number) {
    const next = this.today().find((b) => b.tableId === tableId);
    if (!next) return null;
    const now = new Date(next.startUtc) <= new Date();
    return { now, at: now ? next.endUtc : next.startUtc };
  }

  async loadTables() {
    const [live, gone, today] = await Promise.all([
      this.api.get<DiningTable[]>('tables'), this.showDeleted() ? this.api.get<DiningTable[]>('tables', { deleted: true }) : [],
      loadAll<Booking>(this.api, 'bookings', { from: new Date().toISOString(), to: periodRange('today').to, cancelled: false, sortBy: 'start' }),
    ]);
    this.tables.set([...live, ...gone]);
    this.today.set(today);
  }

  tableActions(x: DiningTable): Action[] {
    const manage = this.can('Tables.Manage') && !x.isDeleted;
    return [
      { icon: 'booking', label: 'booking.add', run: () => this.edit(undefined, x.id), show: !x.isDeleted },
      { icon: 'restore', label: 'restore', run: () => this.after(this.api.post(`tables/${x.id}/restore`).then(() => true)), show: x.isDeleted },
      { icon: 'trash', label: 'archive', danger: true, show: manage, run: () => this.after(this.dialogs.confirm({ title: 'archive.title', message: 'table.archive.message', args: { n: x.number }, action: 'archive', danger: true, save: () => this.api.delete(`tables/${x.id}`) })) },
    ];
  }
  actions(b: Booking): Action[] {
    const open = !b.isCancelled;
    return [
      { icon: 'edit', label: 'edit', run: () => this.edit(b), show: open }, this.history('Booking', b.id),
      { icon: 'void', label: 'booking.cancel', danger: true, show: open, run: () => this.after(this.dialogs.confirm({ title: 'booking.cancel', message: 'booking.cancel.message', args: { name: b.customerName }, action: 'booking.cancel', danger: true, save: () => this.api.post(`bookings/${b.id}/cancel`) })) },
    ];
  }
  edit(booking?: Booking, table?: number) { return this.after(this.dialogs.open(BookingForm, { booking, tables: this.live(), table: table ?? this.list.query()['tableId'] })); }
  addTable() { return this.after(this.api.post('tables').then(() => true)); }
  private async after(done: Promise<unknown>) { if (await done) { this.toasts.show('saved'); await Promise.all([this.list.reload(), this.loadTables()]); } }
}
