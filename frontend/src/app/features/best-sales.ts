import { Component, computed, inject, signal } from '@angular/core';
import { Api } from '../core/api';
import { I18n } from '../core/i18n';
import { ListState } from '../core/list-state';
import { BestSale, BestSalesReport } from '../core/models';
import { photoUrl } from '../core/photo';
import { LIST_UI } from '../ui';

@Component({
  selector: 'app-best-sales',
  imports: [LIST_UI],
  host: { class: 'page' },
  styles: `.share { display: block; height: 6px; min-width: 90px; margin-top: 4px; border-radius: 3px; background: var(--input); } .share i { display: block; height: 100%; border-radius: 3px; background: var(--coral); }`,
  template: `
    <div class="toolbar">
      <app-search [list]="list" />
      <app-pick [list]="list" key="category" [label]="t('category')" [options]="categories()" />
      <app-period [list]="list" />
      @if ((list.extra()?.currencies?.length ?? 0) > 1) {
        <label class="filter"><span>{{ t('currency') }}</span><select (change)="list.set({ currency: $any($event.target).value })">@for (c of list.extra()!.currencies; track c) { <option [value]="c" [selected]="c === list.extra()!.currencyCode">{{ c }}</option> }</select></label>
      }
      <app-clear [list]="list" />
      <div class="end"><app-export [list]="list" name="best-sales" /></div>
    </div>
    @if (list.extra(); as r) { <div class="cards">
      <div class="card stat"><small>{{ t('best.total') }}</small><b>{{ i18n.money(r.total, r.currencyCode) }}</b></div>
      <div class="card stat"><small>{{ t('best.pieces') }}</small><b>{{ i18n.number(r.totalQuantity) }}</b></div>
      <div class="card stat"><small>{{ t('best.items') }}</small><b>{{ i18n.number(list.total()) }}</b></div>
    </div> }
    <app-list [list]="list"><table>
      <thead><tr><th app-sort="item" [list]="list">{{ t('item') }}</th><th app-sort="category" [list]="list">{{ t('category') }}</th><th class="num" app-sort="quantity" [list]="list">{{ t('best.sold') }}</th><th class="num" app-sort="total" [list]="list">{{ t('total') }}</th><th>{{ t('best.share') }}</th><th app-sort="firstSale" [list]="list">{{ t('best.first') }}</th><th app-sort="lastSale" [list]="list">{{ t('best.last') }}</th></tr></thead>
      <tbody>@for (s of list.items(); track s.menuItemId) { <tr>
        <td><div class="named"><span class="thumb"><img [src]="photo(s)" [class.none]="!s.photoName" alt="" width="38" height="38" loading="lazy" /></span><b><bdi>{{ s.item }}</bdi></b> @if (s.isDeleted) { <span class="pill">{{ t('deleted') }}</span> }</div></td><td><bdi>{{ s.category }}</bdi></td><td class="num">{{ i18n.number(s.quantity) }}</td><td class="num">{{ i18n.money(s.total, currency()) }}</td>
        <td>{{ share(s) }}%<span class="share" aria-hidden="true"><i [style.width.%]="share(s)"></i></span></td><td class="nowrap">{{ i18n.day(s.firstSaleUtc) }}</td><td class="nowrap">{{ i18n.day(s.lastSaleUtc) }}</td></tr> }</tbody>
    </table></app-list>`,
})
export class BestSalesPage {
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly list = new ListState<BestSale, BestSalesReport>('reports/best-sales', { sortBy: 'total', sortDir: 'desc' });
  readonly categories = signal<string[]>([]);
  readonly currency = computed(() => this.list.extra()?.currencyCode);
  constructor() { void inject(Api).get<string[]>('menu/categories').then((c) => this.categories.set(c)); }
  photo(s: BestSale) { return photoUrl({ id: s.menuItemId, photoName: s.photoName }); }
  share(s: BestSale) { const total = this.list.extra()?.total; return total ? Math.round((s.total / total) * 1000) / 10 : 0; }
}
