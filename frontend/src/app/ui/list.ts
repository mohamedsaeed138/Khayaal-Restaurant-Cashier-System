import { CdkMenu, CdkMenuItem, CdkMenuTrigger } from '@angular/cdk/menu';
import { Component, computed, inject, input, linkedSignal, signal } from '@angular/core';
import { Api } from '../core/api';
import { I18n } from '../core/i18n';
import { ListRef, ListState } from '../core/list-state';
import { Session } from '../core/session';
import { Icon, IconName } from './icon';
import { errorKey } from './toasts';

/** Loading, empty and error states around a table, with the result count and pages below it. */
@Component({
  selector: 'app-list',
  imports: [Icon],
  host: { class: 'list' },
  template: `
    @if (list().error(); as e) {
      <div class="state" role="alert"><app-icon name="warn" /><h3>{{ t(key(e)) }}</h3><button type="button" class="btn ghost" (click)="list().reload()">{{ t('retry') }}</button></div>
    } @else if (list().loading() && !list().items().length) {
      <div class="skeleton" [attr.aria-label]="t('loading')">@for (row of [1, 2, 3, 4, 5, 6]; track row) { <i></i> }</div>
    } @else if (!list().items().length) {
      <div class="state"><img src="icons/icon-192.png" alt="" width="64" height="64" />
        <h3>{{ t(list().filtered() ? 'empty.filtered' : 'empty') }}</h3>
        @if (list().filtered()) { <button type="button" class="btn ghost" (click)="list().clear()">{{ t('filters.clear') }}</button> }
      </div>
    }
    <div class="table-wrap" [hidden]="!list().items().length || !!list().error()" [class.stale]="list().loading()"><ng-content /></div>
    @if (list().items().length && !list().error()) {
      <nav class="pager" [attr.aria-label]="t('pages')">
        <span>{{ t('pager.range', { from: first(), to: first() + list().items().length - 1, total: i18n.number(list().total()) }) }}</span>
        <label>{{ t('pager.size') }}
          <select [value]="size()" (change)="list().set({ pageSize: +$any($event.target).value })">@for (n of [10, 25, 50, 100]; track n) { <option [value]="n" [selected]="n === size()">{{ n }}</option> }</select>
        </label>
        <button type="button" class="icon-btn" [disabled]="page() <= 1" [attr.aria-label]="t('pager.prev')" (click)="list().set({ page: page() - 1 })"><app-icon name="prev" /></button>
        <span>{{ t('pager.page', { page: page(), pages: pages() }) }}</span>
        <button type="button" class="icon-btn" [disabled]="page() >= pages()" [attr.aria-label]="t('pager.next')" (click)="list().set({ page: page() + 1 })"><app-icon name="next" /></button>
      </nav>
    }`,
})
export class List {
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly list = input.required<ListRef>();
  readonly page = computed(() => Number(this.list().query()['page']));
  readonly size = computed(() => Number(this.list().query()['pageSize']));
  readonly pages = computed(() => Math.max(1, Math.ceil(this.list().total() / this.size())));
  readonly first = computed(() => (this.page() - 1) * this.size() + 1);
  readonly key = (e: NonNullable<ReturnType<ListRef['error']>>) => errorKey(this.i18n, e);
}

@Component({
  selector: 'th[app-sort]',
  template: `<button type="button" (click)="list().sort(column())"><ng-content />@if (dir()) { <span aria-hidden="true">{{ dir() === 'ascending' ? '▲' : '▼' }}</span> }</button>`,
  host: { '[attr.aria-sort]': 'dir()' },
})
export class Sort {
  readonly column = input.required<string>({ alias: 'app-sort' });
  readonly list = input.required<ListRef>();
  readonly dir = computed(() => {
    const q = this.list().query();
    return q['sortBy'] === this.column() ? (q['sortDir'] === 'desc' ? 'descending' : 'ascending') : null;
  });
}

@Component({
  selector: 'app-search',
  imports: [Icon],
  template: `<label class="filter search"><span>{{ label() || t('search') }}</span><app-icon name="search" /><input type="search" [value]="list().query()['search'] ?? ''" (input)="type($any($event.target).value)" maxlength="100" autocomplete="off" /></label>`,
})
export class Search {
  readonly t = inject(I18n).t;
  readonly list = input.required<ListRef>();
  readonly label = input('');
  private timer = 0;
  type(text: string) {
    clearTimeout(this.timer);
    this.timer = window.setTimeout(() => this.list().set({ search: text.trim() }), 250);
  }
}

export interface Choice { value: string | number | boolean; label: string }

/** A dropdown filter. "All" is always there. */
@Component({
  selector: 'app-pick',
  template: `<label class="filter"><span>{{ label() }}</span>
    <select (change)="pick($any($event.target).selectedIndex)">
      <option [selected]="current() === undefined">{{ t('all') }}</option>
      @for (o of choices(); track o.value) { <option [selected]="current() === o.value">{{ o.label }}</option> }
    </select></label>`,
})
export class Pick {
  readonly t = inject(I18n).t;
  readonly list = input.required<ListRef>();
  readonly label = input.required<string>();
  readonly key = input.required<string>();
  readonly options = input.required<readonly (Choice | string)[]>();
  readonly choices = computed(() => this.options().map((o) => (typeof o === 'string' ? { value: o, label: o } : o)));
  readonly current = computed(() => this.list().query()[this.key()] ?? undefined);
  pick(index: number) { this.list().set({ [this.key()]: index ? this.choices()[index - 1].value : undefined }); }
}

export type PeriodName = 'all' | 'upcoming' | 'today' | 'week' | 'month' | 'custom';

/** Local days to an exact UTC range. The end is the start of the next day and is not included. */
export function periodRange(name: PeriodName, now = new Date()): { from?: string; to?: string } {
  const day = (add: number) => new Date(now.getFullYear(), now.getMonth(), now.getDate() + add);
  const range = (from: Date, to: Date) => ({ from: from.toISOString(), to: to.toISOString() });
  switch (name) {
    case 'upcoming': return { from: now.toISOString(), to: undefined };
    case 'today': return range(day(0), day(1));
    // The week starts on Saturday, as it does in Egypt.
    case 'week': { const back = (now.getDay() + 1) % 7; return range(day(-back), day(7 - back)); }
    case 'month': return range(new Date(now.getFullYear(), now.getMonth(), 1), new Date(now.getFullYear(), now.getMonth() + 1, 1));
    default: return { from: undefined, to: undefined };
  }
}

@Component({
  selector: 'app-period',
  template: `
    <label class="filter"><span>{{ t('period') }}</span>
      <select (change)="choose($any($event.target).value)">@for (n of names(); track n) { <option [value]="n" [selected]="n === (chosen() ?? initial())">{{ t('period.' + n) }}</option> }</select></label>
    @if (chosen() === 'custom') {
      <label class="filter"><span>{{ t('from') }}</span><input type="date" [max]="to()" (change)="from.set($any($event.target).value); custom()" /></label>
      <label class="filter"><span>{{ t('to') }}</span><input type="date" [min]="from()" (change)="to.set($any($event.target).value); custom()" /></label>
    }`,
})
export class Period {
  readonly t = inject(I18n).t;
  readonly list = input.required<ListRef>();
  readonly future = input(false);
  readonly initial = input<PeriodName>('all');
  readonly chosen = linkedSignal<number, PeriodName | null>({ source: () => this.list().cleared(), computation: () => null });
  readonly from = linkedSignal({ source: () => this.list().cleared(), computation: () => '' });
  readonly to = linkedSignal({ source: () => this.list().cleared(), computation: () => '' });
  readonly names = computed<PeriodName[]>(() => [...(this.future() ? (['upcoming'] as const) : []), 'today', 'week', 'month', 'all', 'custom']);
  choose(name: PeriodName) { this.chosen.set(name); if (name !== 'custom') this.list().set(periodRange(name)); }
  custom() {
    const day = (text: string, add: number) => { if (!text) return undefined; const [y, m, d] = text.split('-').map(Number); return new Date(y, m - 1, d + add).toISOString(); };
    this.list().set({ from: day(this.from(), 0), to: day(this.to(), 1) });
  }
}

/** Undoes every filter at once. Only there while something is filtered. */
@Component({
  selector: 'app-clear',
  imports: [Icon],
  template: `@if (list().filtered()) { <button type="button" class="btn ghost clear" [title]="t('filters.clear')" (click)="list().clear()"><app-icon name="close" /> {{ t('filters.clear_short') }}</button> }`,
})
export class Clear {
  readonly t = inject(I18n).t;
  readonly list = input.required<ListRef>();
}

/** Shown only to people who may restore records. */
@Component({
  selector: 'app-deleted',
  template: `@if (can('Data.Restore')) { <label class="check"><input type="checkbox" [checked]="!!list().query()['deleted']" (change)="list().set({ deleted: $any($event.target).checked || undefined })" /> {{ t('deleted.show') }}</label> }`,
})
export class Deleted {
  readonly t = inject(I18n).t;
  readonly can = inject(Session).can;
  readonly list = input.required<ListRef>();
}

@Component({
  selector: 'app-export',
  imports: [Icon],
  template: `@if (can('Data.Export')) { <button type="button" class="btn ghost" [disabled]="busy()" (click)="run()"><app-icon name="download" /> {{ t('export') }}</button> }`,
})
export class Export {
  private readonly api = inject(Api);
  private readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly can = inject(Session).can;
  readonly list = input.required<ListState<unknown>>();
  readonly name = input.required<string>();
  readonly busy = signal(false);
  async run() {
    this.busy.set(true);
    try { await this.api.download(`export/${this.name()}`, { ...this.list().query(), lang: this.i18n.lang(), offset: new Date().getTimezoneOffset() }); }
    finally { this.busy.set(false); }
  }
}

export interface Action { icon: IconName; label: string; run: () => unknown; danger?: boolean; show?: boolean }

/** The "more" menu of a row. Rare and dangerous actions live here, away from the everyday ones. */
@Component({
  selector: 'app-actions',
  imports: [CdkMenu, CdkMenuItem, CdkMenuTrigger, Icon],
  template: `
    @if (shown().length) {
      <button type="button" class="icon-btn" [cdkMenuTriggerFor]="menu" [attr.aria-label]="t('actions') + (of() ? ': ' + of() : '')"><app-icon name="more" /></button>
      <ng-template #menu><div class="menu" cdkMenu>
        @for (a of shown(); track a.label) { <button type="button" cdkMenuItem [class.danger]="a.danger" (cdkMenuItemTriggered)="a.run()"><app-icon [name]="a.icon" /> {{ t(a.label) }}</button> }
      </div></ng-template>
    }`,
})
export class Actions {
  readonly t = inject(I18n).t;
  readonly items = input.required<Action[]>();
  readonly of = input('');
  readonly shown = computed(() => this.items().filter((a) => a.show !== false));
}
