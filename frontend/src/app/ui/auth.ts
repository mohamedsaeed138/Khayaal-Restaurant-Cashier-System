import { Component, Directive, ElementRef, afterNextRender, inject, model, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiError } from '../core/api';
import { I18n } from '../core/i18n';
import { Field } from './dialog';
import { LanguagePicker, ThemePicker } from './pickers';
import { formErrorKey } from './toasts';

/** The frame of every page people see before signing in: theme and language in the corner, the form in the middle. */
@Component({
  selector: 'app-auth',
  imports: [LanguagePicker, ThemePicker],
  host: { class: 'auth' },
  template: `<header><app-theme-picker /><app-language-picker /></header><main><ng-content /></main>`,
})
export class AuthFrame {}

/** The new password, typed twice. `problem` holds the text key of what is wrong, or nothing. */
@Component({
  selector: 'app-new-password',
  imports: [Field, FormsModule],
  host: { class: 'fields' },
  template: `
    <app-field [label]="t('password.new')" [hint]="t('password.hint')"><input name="next" type="password" [(ngModel)]="next" autocomplete="new-password" dir="ltr" required maxlength="128" /></app-field>
    <app-field [label]="t('password.repeat')"><input name="repeat" type="password" [(ngModel)]="repeat" autocomplete="new-password" dir="ltr" required maxlength="128" /></app-field>`,
})
export class NewPassword {
  readonly t = inject(I18n).t;
  readonly next = model('');
  readonly repeat = signal('');
  problem(current?: string) {
    if (this.next().length < 8) return 'error.user.weak_password';
    if (this.next() !== this.repeat()) return 'password.mismatch';
    return this.next() === current ? 'invalid.SamePassword' : '';
  }
  clear() { this.next.set(''); this.repeat.set(''); }
}

/** Moves the focus to a result that replaced the form, so keyboard and screen reader users are not left behind. */
@Directive({ selector: '[appFocus]', host: { tabindex: '-1' } })
export class Focus {
  constructor() { const host = inject<ElementRef<HTMLElement>>(ElementRef); afterNextRender(() => host.nativeElement.focus()); }
}

/** Busy and error state of a form that is a page of its own rather than a dialog. */
export function formState() {
  const i18n = inject(I18n);
  const busy = signal(false), error = signal('');
  /** True when the work succeeded. */
  const run = async (work: () => Promise<unknown>) => {
    if (busy()) return false;
    busy.set(true);
    error.set('');
    try { await work(); return true; }
    catch (e) { if (!(e instanceof ApiError)) throw e; error.set(formErrorKey(i18n, e)); return false; }
    finally { busy.set(false); }
  };
  return { busy, error, run };
}

export const AUTH_UI = [AuthFrame, Focus, NewPassword] as const;
