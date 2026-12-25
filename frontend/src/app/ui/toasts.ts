import { Component, Injectable, inject, signal } from '@angular/core';
import { ApiError } from '../core/api';
import { Args, I18n } from '../core/i18n';
import { Icon } from './icon';

interface Toast { id: number; text: string; kind: 'good' | 'bad'; code?: string }

@Injectable({ providedIn: 'root' })
export class Toasts {
  private readonly i18n = inject(I18n);
  private next = 0;
  readonly list = signal<Toast[]>([]);

  show(key: string, kind: Toast['kind'] = 'good', args?: Args, code?: string) {
    const id = this.next++;
    this.list.update((l) => [...l.slice(-2), { id, text: this.i18n.t(key, args), kind, code }]);
    setTimeout(() => this.close(id), kind === 'good' ? 3500 : 9000);
  }
  error(e: ApiError) { this.show(errorKey(this.i18n, e), 'bad', undefined, e.status >= 500 || !this.i18n.has('error.' + e.code) ? e.errorId : undefined); }
  close(id: number) { this.list.update((l) => l.filter((t) => t.id !== id)); }
}

export const errorKey = (i18n: I18n, e: ApiError) => (i18n.has('error.' + e.code) ? 'error.' + e.code : 'error.unknown');
/** For forms that are pages: names what is wrong with the first refused field. */
export function formErrorKey(i18n: I18n, e: ApiError) {
  if (e.status === 429) return 'error.http.429';
  const code = Object.values(e.fields)[0]?.[0];
  return code && i18n.has('invalid.' + code) ? 'invalid.' + code : errorKey(i18n, e);
}

@Component({
  selector: 'app-toasts',
  imports: [Icon],
  host: { 'aria-live': 'polite', class: 'toasts' },
  template: `
    @for (toast of toasts.list(); track toast.id) {
      <div class="toast" animate.leave="leaving" [class.bad]="toast.kind === 'bad'">
        <app-icon [name]="toast.kind === 'bad' ? 'warn' : 'check'" />
        <p>{{ toast.text }} @if (toast.code) { <small>{{ t('error.code') }} <bdi>{{ toast.code }}</bdi></small> }</p>
        <button type="button" class="icon-btn" [attr.aria-label]="t('close')" (click)="toasts.close(toast.id)"><app-icon name="close" /></button>
      </div>
    }`,
})
export class ToastHost { readonly toasts = inject(Toasts); readonly t = inject(I18n).t; }
