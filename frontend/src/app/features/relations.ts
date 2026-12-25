import { DIALOG_DATA } from '@angular/cdk/dialog';
import { Component, inject, signal } from '@angular/core';
import { Api } from '../core/api';
import { historyAction } from '../core/history';
import { I18n } from '../core/i18n';
import { ListState } from '../core/list-state';
import { loadAll } from '../core/load-all';
import { Material, MenuItem, Recipe } from '../core/models';
import { Session } from '../core/session';
import { FORM_UI, LIST_UI } from '../ui';
import { Dialogs } from '../ui/dialog';
import { Action, Choice } from '../ui/list';
import { Toasts } from '../ui/toasts';

interface Choices { items: Choice[]; materials: (Choice & { unit: string })[] }

@Component({
  selector: 'app-recipe-form',
  imports: [FORM_UI],
  template: `
    <app-dialog [heading]="t(data.line ? 'recipe.edit' : 'recipe.add')" [save]="save" [blocked]="!item() || !material() || !(quantity()! > 0)">
      <app-field [label]="t('item')" name="menuItemId"><select name="item" [ngModel]="item()" (ngModelChange)="item.set($event)">@for (o of data.items; track o.value) { <option [ngValue]="o.value">{{ o.label }}</option> }</select></app-field>
      <app-field [label]="t('material')" name="rawMaterialId"><select name="material" [ngModel]="material()" (ngModelChange)="material.set($event)">@for (o of data.materials; track o.value) { <option [ngValue]="o.value">{{ o.label }}</option> }</select></app-field>
      <app-field [label]="t('recipe.quantity') + ' (' + unit() + ')'" name="quantityNeeded" [hint]="t('recipe.quantity.hint')"><input name="quantity" type="number" inputmode="decimal" min="0" step="any" [ngModel]="quantity()" (ngModelChange)="quantity.set($event)" /></app-field>
    </app-dialog>`,
})
export class RecipeForm {
  private readonly api = inject(Api);
  readonly t = inject(I18n).t;
  readonly data = inject<Choices & { line?: Recipe; item?: number }>(DIALOG_DATA);
  readonly item = signal(this.data.line?.menuItemId ?? this.data.item ?? null);
  readonly material = signal(this.data.line?.rawMaterialId ?? null);
  readonly quantity = signal<number | null>(this.data.line?.quantityNeeded ?? null);
  readonly unit = () => this.data.materials.find((m) => m.value === this.material())?.unit ?? this.t('unit');
  readonly save = () => {
    const body = { menuItemId: this.item(), rawMaterialId: this.material(), quantityNeeded: this.quantity() };
    return this.data.line ? this.api.put(`recipes/${this.data.line.id}`, body) : this.api.post('recipes', body);
  };
}

@Component({
  selector: 'app-relations',
  imports: [LIST_UI],
  host: { class: 'page' },
  template: `
    <div class="toolbar">
      <app-search [list]="list" />
      <app-pick [list]="list" key="menuItemId" [label]="t('item')" [options]="choices().items" />
      <app-pick [list]="list" key="rawMaterialId" [label]="t('material')" [options]="choices().materials" />
      <app-deleted [list]="list" />
      <app-clear [list]="list" />
      <div class="end"><app-export [list]="list" name="recipes" />
        @if (can('Recipes.Manage')) { <button type="button" class="btn" (click)="edit()"><app-icon name="plus" /> {{ t('recipe.add') }}</button> }</div>
    </div>
    <app-list [list]="list"><table>
      <thead><tr><th app-sort="item" [list]="list">{{ t('item') }}</th><th app-sort="material" [list]="list">{{ t('material') }}</th><th class="num" app-sort="quantity" [list]="list">{{ t('recipe.quantity') }}</th><th>{{ t('unit') }}</th><th><span class="sr">{{ t('actions') }}</span></th></tr></thead>
      <tbody>@for (r of list.items(); track r.id) { <tr><td><b><bdi>{{ r.item }}</bdi></b></td><td><bdi>{{ r.material }}</bdi></td><td class="num">{{ i18n.number(r.quantityNeeded) }}</td><td><bdi>{{ r.unit }}</bdi></td>
        <td class="row-end"><app-actions [items]="actions(r)" [of]="r.item + ' / ' + r.material" /></td></tr> }</tbody>
    </table></app-list>`,
})
export class RelationsPage {
  private readonly api = inject(Api);
  private readonly dialogs = inject(Dialogs);
  private readonly toasts = inject(Toasts);
  private readonly history = historyAction();
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly can = inject(Session).can;
  readonly list = new ListState<Recipe>('recipes', { sortBy: 'item' });
  readonly choices = signal<Choices>({ items: [], materials: [] });

  constructor() {
    void (async () => {
      const [items, materials] = await Promise.all([loadAll<MenuItem>(this.api, 'menu', { sortBy: 'name' }), loadAll<Material>(this.api, 'materials', { sortBy: 'name' })]);
      this.choices.set({ items: items.map((i) => ({ value: i.id, label: i.name })), materials: materials.map((m) => ({ value: m.id, label: m.name, unit: m.unit })) });
    })();
  }

  actions(r: Recipe): Action[] {
    const manage = this.can('Recipes.Manage') && !r.isDeleted;
    return [
      { icon: 'edit', label: 'edit', run: () => this.edit(r), show: manage },
      this.history('RecipeLine', r.id),
      { icon: 'restore', label: 'restore', run: () => this.after(this.api.post(`recipes/${r.id}/restore`).then(() => true)), show: r.isDeleted && this.can('Data.Restore') },
      { icon: 'trash', label: 'remove', danger: true, show: manage, run: () => this.after(this.dialogs.confirm({ title: 'remove.title', message: 'recipe.remove.message', args: { item: r.item, material: r.material }, action: 'remove', danger: true, save: () => this.api.delete(`recipes/${r.id}`) })) },
    ];
  }
  edit(line?: Recipe) { return this.after(this.dialogs.open(RecipeForm, { ...this.choices(), line, item: this.list.query()['menuItemId'] })); }
  private async after(done: Promise<unknown>) { if (await done) { this.toasts.show('saved'); await this.list.reload(); } }
}
