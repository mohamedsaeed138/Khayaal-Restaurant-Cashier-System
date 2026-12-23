import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../core/api';
import { I18n } from '../core/i18n';
import { Session } from '../core/session';
import { FORM_UI } from '../ui';
import { Dialogs } from '../ui/dialog';
import { Toasts } from '../ui/toasts';

@Component({
  selector: 'app-settings',
  imports: [FORM_UI, FormsModule],
  host: { class: 'page' },
  styles: `form { display: grid; gap: 18px; max-width: 520px; }`,
  template: `
    <form class="card" (ngSubmit)="save()">
      <h2>{{ t('currency') }}</h2>
      <app-field [label]="t('settings.currency')" [hint]="t('settings.currency.hint')">
        <select name="currency" [ngModel]="chosen()" (ngModelChange)="picked.set($event)">@for (c of i18n.settings()?.currencies ?? []; track c.code) { <option [ngValue]="c.code">{{ c.code }} · {{ name(c.code) }} ({{ i18n.lang() === 'ar' ? c.symbolAr : c.symbol }})</option> }</select>
      </app-field>
      <p>{{ t('settings.example') }}: <b>{{ i18n.money(1234.5, chosen()) }}</b></p>
      <div><button class="btn" [disabled]="chosen() === i18n.currency()?.code">{{ t('save') }}</button></div>
    </form>`,
})
export class SettingsPage {
  private readonly api = inject(Api);
  private readonly session = inject(Session);
  private readonly dialogs = inject(Dialogs);
  private readonly toasts = inject(Toasts);
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly picked = signal<string | null>(null);
  readonly chosen = computed(() => this.picked() ?? this.i18n.currency()?.code ?? 'EGP');
  readonly name = (code: string) => new Intl.DisplayNames(this.i18n.lang(), { type: 'currency' }).of(code);

  async save() {
    const code = this.chosen();
    if (!(await this.dialogs.confirm({ title: 'settings.confirm.title', message: 'settings.confirm.message', args: { code }, action: 'settings.confirm.action', danger: true, save: () => this.api.put('settings', { currencyCode: code }) }))) return;
    await this.session.loadSettings();
    this.toasts.show('saved');
  }
}
