import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { ApiError } from '../core/api';
import { I18n } from '../core/i18n';
import { Session } from '../core/session';
import { FORM_UI } from '../ui';
import { errorKey } from '../ui/toasts';

const STYLES = `
  .screen { min-height: 100dvh; display: grid; place-items: center; padding: 20px; }
  form { display: grid; gap: 18px; width: min(420px, 100%); padding: 32px; background: var(--panel); border-radius: 20px; }
  .welcome { display: grid; justify-items: center; gap: 6px; text-align: center; }
  .welcome p { font-size: 1.15rem; font-weight: 700; } .welcome [lang=ar] { color: var(--coral-light); }
  .form-error { border-radius: 10px; }
  .langs { display: flex; justify-content: center; gap: 8px; }
  .langs [aria-pressed=true] { background: var(--coral); color: var(--on-coral); }`;

@Component({
  selector: 'app-login',
  imports: [FORM_UI],
  styles: STYLES,
  template: `
    <main class="screen">
      <form (ngSubmit)="submit()">
        <div class="welcome">
          <img src="brand/logo.webp" alt="" width="128" height="128" />
          <h1 class="sr">Khayaal</h1>
          <p lang="en" dir="ltr">Welcome To Khayaal System !</p>
          <p lang="ar" dir="rtl">مرحبا بك في نظام خيال !</p>
        </div>
        @if (ended && !error()) { <p role="status">{{ t('login.ended') }}</p> }
        <app-field [label]="t('login.user')"><input name="username" [ngModel]="userName()" (ngModelChange)="userName.set($event)" autocomplete="username" autocapitalize="none" spellcheck="false" dir="ltr" required maxlength="30" autofocus /></app-field>
        <app-field [label]="t('login.password')"><input name="password" type="password" [ngModel]="password()" (ngModelChange)="password.set($event)" autocomplete="current-password" dir="ltr" required maxlength="128" /></app-field>
        @if (error()) { <p class="form-error" role="alert"><app-icon name="warn" /> {{ t(error()) }}</p> }
        <button class="btn big" [disabled]="busy() || !userName().trim() || !password()">{{ t(busy() ? 'working' : 'login.submit') }}</button>
        <div class="langs">
          <button type="button" class="btn ghost" lang="en" [attr.aria-pressed]="i18n.lang() === 'en'" (click)="i18n.use('en')">English</button>
          <button type="button" class="btn ghost" lang="ar" [attr.aria-pressed]="i18n.lang() === 'ar'" (click)="i18n.use('ar')">العربية</button>
        </div>
      </form>
    </main>`,
})
export class LoginPage {
  private readonly session = inject(Session);
  private readonly router = inject(Router);
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly ended = inject(ActivatedRoute).snapshot.queryParams['ended'];
  readonly userName = signal('');
  readonly password = signal('');
  readonly busy = signal(false);
  readonly error = signal('');

  constructor() { if (this.session.user()) void this.router.navigateByUrl('/'); }

  async submit() {
    this.busy.set(true);
    this.error.set('');
    try {
      await this.session.signIn(this.userName().trim(), this.password());
      await this.router.navigateByUrl('/');
    } catch (e) {
      if (!(e instanceof ApiError)) throw e;
      this.error.set(e.status === 429 ? 'error.http.429' : errorKey(this.i18n, e));
      this.password.set('');
    } finally { this.busy.set(false); }
  }
}

@Component({
  selector: 'app-password',
  imports: [FORM_UI],
  styles: STYLES,
  template: `
    <main class="screen">
      <form (ngSubmit)="submit()">
        <div class="welcome"><img src="brand/logo.webp" alt="" width="88" height="88" /><h1>{{ t('password.change') }}</h1>
          @if (forced) { <p>{{ t('password.forced') }}</p> }</div>
        <input class="sr" name="username" autocomplete="username" [value]="session.user()?.userName ?? ''" tabindex="-1" aria-hidden="true" readonly />
        <app-field [label]="t('password.current')"><input name="current" type="password" [ngModel]="current()" (ngModelChange)="current.set($event)" autocomplete="current-password" dir="ltr" required /></app-field>
        <app-field [label]="t('password.new')" [hint]="t('password.hint')"><input name="next" type="password" [ngModel]="next()" (ngModelChange)="next.set($event)" autocomplete="new-password" dir="ltr" required maxlength="128" /></app-field>
        <app-field [label]="t('password.repeat')"><input name="repeat" type="password" [ngModel]="repeat()" (ngModelChange)="repeat.set($event)" autocomplete="new-password" dir="ltr" required /></app-field>
        @if (error()) { <p class="form-error" role="alert"><app-icon name="warn" /> {{ t(error()) }}</p> }
        <button class="btn big" [disabled]="busy()">{{ t(busy() ? 'working' : 'save') }}</button>
        <button type="button" class="btn ghost" (click)="leave()">{{ t(forced ? 'signout' : 'cancel') }}</button>
      </form>
    </main>`,
})
export class PasswordPage {
  readonly session = inject(Session);
  private readonly router = inject(Router);
  private readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly forced = this.session.user()?.mustChangePassword ?? false;
  readonly current = signal('');
  readonly next = signal('');
  readonly repeat = signal('');
  readonly busy = signal(false);
  readonly error = signal('');

  constructor() { if (!this.session.user()) void this.router.navigateByUrl('/login'); }

  async submit() {
    if (this.next().length < 8) return this.error.set('error.user.weak_password');
    if (this.next() !== this.repeat()) return this.error.set('password.mismatch');
    if (this.next() === this.current()) return this.error.set('invalid.SamePassword');
    this.busy.set(true);
    this.error.set('');
    try {
      await this.session.changePassword(this.current(), this.next());
      await this.router.navigateByUrl('/');
    } catch (e) {
      if (!(e instanceof ApiError)) throw e;
      this.error.set(errorKey(this.i18n, e));
    } finally { this.busy.set(false); }
  }

  leave() { return this.forced ? this.session.signOut() : this.router.navigateByUrl('/'); }
}
