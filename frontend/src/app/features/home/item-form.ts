import { DIALOG_DATA } from '@angular/cdk/dialog';
import { Component, inject, signal } from '@angular/core';
import { Api } from '../../core/api';
import { I18n } from '../../core/i18n';
import { MenuItem } from '../../core/models';
import { FORM_UI } from '../../ui';

/** The item's photo, or the original placeholder. */
export function photoUrl(item?: MenuItem) { return item?.photoName ? `/api/menu/images/${item.id}/${item.photoName}` : 'brand/item-placeholder.webp'; }

@Component({
  selector: 'app-item-form',
  imports: [FORM_UI],
  template: `
    <app-dialog [heading]="t(data.item ? 'menu.edit' : 'menu.add')" [save]="save" [blocked]="!name().trim() || !category().trim() || !(price()! > 0)">
      <div class="photo"><img [src]="preview() || photo" alt="" width="120" height="120" />
        <app-field [label]="t('menu.photo')" [optional]="true" [hint]="t('menu.photo.hint')"><input type="file" accept="image/png,image/jpeg,image/webp" (change)="pick($any($event.target).files[0])" /></app-field></div>
      <app-field [label]="t('name')" name="name"><input name="name" [ngModel]="name()" (ngModelChange)="name.set($event)" maxlength="50" autocomplete="off" /></app-field>
      <div class="pair">
        <app-field [label]="t('category')" name="category"><input name="category" list="menu-categories" [ngModel]="category()" (ngModelChange)="category.set($event)" maxlength="50" autocomplete="off" /></app-field>
        <app-field [label]="t('price') + ' (' + symbol() + ')'" name="price"><input name="price" type="number" inputmode="decimal" min="0" step="any" [ngModel]="price()" (ngModelChange)="price.set($event)" /></app-field>
      </div>
      <datalist id="menu-categories">@for (c of data.categories; track c) { <option [value]="c"></option> }</datalist>
      <app-field [label]="t('description')" [optional]="true" name="description"><textarea name="description" rows="2" [ngModel]="description()" (ngModelChange)="description.set($event)" maxlength="200"></textarea></app-field>
    </app-dialog>`,
  styles: `.photo { display: flex; gap: 16px; align-items: center; } img { object-fit: cover; border-radius: 14px; background: var(--input); }`,
})
export class ItemForm {
  private readonly api = inject(Api);
  private readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly data = inject<{ item?: MenuItem; categories: string[] }>(DIALOG_DATA);
  readonly symbol = () => { const c = this.i18n.currency(); return (this.i18n.lang() === 'ar' ? c?.symbolAr : c?.symbol) ?? ''; };
  readonly name = signal(this.data.item?.name ?? '');
  readonly category = signal(this.data.item?.category ?? '');
  readonly price = signal<number | null>(this.data.item?.price ?? null);
  readonly description = signal(this.data.item?.description ?? '');
  readonly photo = photoUrl(this.data.item);
  readonly preview = signal('');
  private file?: File;
  private id = this.data.item?.id;
  private version: string | null = this.data.item?.version ?? null;

  pick(file?: File) {
    if (this.preview()) URL.revokeObjectURL(this.preview());
    this.file = file;
    this.preview.set(file ? URL.createObjectURL(file) : '');
  }

  readonly save = async () => {
    const body = { name: this.name(), category: this.category(), price: this.price(), description: this.description(), version: this.version };
    if (this.id) await this.api.put(`menu/${this.id}`, body); else this.id = await this.api.post<number>('menu', body);
    // If only the photo fails, trying again must update this item, not create a second one.
    this.version = null;
    if (this.file) {
      const form = new FormData();
      form.append('file', this.file);
      await this.api.put(`menu/${this.id}/image`, form);
    }
  };
}
