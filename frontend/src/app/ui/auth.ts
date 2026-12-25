import { Component, DestroyRef, Directive, ElementRef, afterNextRender, computed, inject, input, model, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiError } from '../core/api';
import { I18n } from '../core/i18n';
import { Field } from './dialog';
import { Icon } from './icon';
import { PageNav } from './page-nav';
import { LanguagePicker, ThemePicker } from './pickers';
import { formErrorKey } from './toasts';

// Shown together, so everyone at the till is greeted in their own language, whichever one is on.
const GREETINGS = { en: ['Good morning', 'Good afternoon', 'Good evening'], ar: ['صباح الخير', 'نهارك سعيد', 'مساء الخير'] };

/** 0 morning, 1 afternoon, 2 evening. A cafe open past midnight is still in its evening. */
export const partOfDay = (hour: number) => (hour < 4 || hour >= 17 ? 2 : hour < 12 ? 0 : 1);

/** The frame of every page people see before signing in: the welcome in a tiled doorway, the form beside it, or below it on a phone. */
@Component({
  selector: 'app-auth',
  imports: [LanguagePicker, PageNav, ThemePicker],
  host: { class: 'auth' },
  template: `
    <aside class="brand"><div class="door">
      <img src="brand/logo-ink.svg" alt="Khayaal Restaurant &amp; Cafe" width="566" height="160" />
      <p class="greeting">{{ greetings[lang()][part()] }}</p>
      <p class="second" [lang]="other()" [dir]="other() === 'ar' ? 'rtl' : 'ltr'">{{ greetings[other()][part()] }}</p>
      <p class="start">{{ t('login.welcome') }}</p>
    </div></aside>
    <div class="side"><header><app-page-nav /><app-theme-picker /><app-language-picker /></header><main><ng-content /></main></div>`,
})
export class AuthFrame {
  private readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly lang = this.i18n.lang;
  readonly other = computed(() => (this.lang() === 'ar' ? 'en' : 'ar'));
  readonly greetings = GREETINGS;
  readonly part = signal(partOfDay(new Date().getHours()));
  constructor() {
    // A till can stay on this page from morning to evening.
    const timer = setInterval(() => this.part.set(partOfDay(new Date().getHours())), 60_000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }
}

/** Moves the focus to a result that replaced the form, so keyboard and screen reader users are not left behind. */
@Directive({ selector: '[appFocus]', host: { tabindex: '-1' } })
export class Focus {
  constructor() { const host = inject<ElementRef<HTMLElement>>(ElementRef); afterNextRender(() => host.nativeElement.focus()); }
}

/** What happened, then what to do next. With `page` it takes the place of the form. */
@Component({
  selector: 'app-message',
  imports: [Focus, Icon],
  host: { class: 'message', '[class]': 'kind()', '[class.whole]': 'page()', '[attr.role]': `kind() === 'bad' ? 'alert' : 'status'` },
  template: `
    <span class="mark"><app-icon [name]="icon()" /></span>
    @if (page()) { <h1 appFocus>{{ heading() }}</h1> } @else { <strong>{{ heading() }}</strong> }
    <p>{{ text() }}</p>`,
})
export class Message {
  readonly kind = input.required<'bad' | 'good' | 'info' | 'mail'>();
  readonly heading = input.required<string>();
  readonly text = input.required<string>();
  readonly page = input(false);
  readonly icon = computed(() => (({ bad: 'warn', good: 'check', info: 'out', mail: 'mail' }) as const)[this.kind()]);
}

/** Shows or hides the password beside it. Sending the form hides it again. */
@Component({
  selector: 'app-eye',
  imports: [Icon],
  host: { '(document:submit)': 'show(false)' },
  template: `<button type="button" class="icon-btn" [attr.aria-pressed]="shown()" [attr.aria-label]="t('password.show')" [title]="t('password.show')" (click)="show(!shown())"><app-icon [name]="shown() ? 'hide' : 'eye'" /></button>`,
})
export class Eye {
  readonly t = inject(I18n).t;
  readonly for = input.required<HTMLInputElement>();
  readonly shown = signal(false);
  show(on: boolean) { this.shown.set(on); this.for().type = on ? 'text' : 'password'; }
}

/** The new password, typed twice. `problem` holds the text key of what is wrong, or nothing. */
@Component({
  selector: 'app-new-password',
  imports: [Eye, Field, FormsModule],
  host: { class: 'fields' },
  template: `
    <app-field [label]="t('password.new')" [hint]="t('password.hint')"><span class="secret"><input #nextBox name="next" type="password" [(ngModel)]="next" autocomplete="new-password" dir="ltr" required maxlength="128" [attr.aria-label]="t('password.new')" autocapitalize="none" spellcheck="false" /><app-eye [for]="nextBox" /></span></app-field>
    <app-field [label]="t('password.repeat')"><span class="secret"><input #repeatBox name="repeat" type="password" [(ngModel)]="repeat" autocomplete="new-password" dir="ltr" required maxlength="128" [attr.aria-label]="t('password.repeat')" autocapitalize="none" spellcheck="false" /><app-eye [for]="repeatBox" /></span></app-field>`,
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
  const heading = computed(() => i18n.t(i18n.has(error() + '.title') ? error() + '.title' : 'message.failed'));
  return { busy, error, heading, run };
}

export const AUTH_UI = [AuthFrame, Eye, Message, NewPassword] as const;
