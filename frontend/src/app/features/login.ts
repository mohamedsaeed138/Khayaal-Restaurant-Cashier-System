import { Component, inject, signal, viewChild } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { I18n } from '../core/i18n';
import { Session } from '../core/session';
import { FORM_UI } from '../ui';
import { AUTH_UI, NewPassword, formState } from '../ui/auth';

@Component({
  selector: 'app-login',
  imports: [AUTH_UI, FORM_UI, RouterLink],
  template: `
    <app-auth>
      <form (ngSubmit)="submit()">
        <div class="welcome">
          <img src="brand/logo.webp" alt="" width="128" height="128" />
          <h1 class="sr">Khayaal</h1>
          <p class="big-text" lang="en" dir="ltr">Welcome To Khayaal System !</p>
          <p class="big-text" lang="ar" dir="rtl">مرحبا بك في نظام خيال !</p>
        </div>
        @if (ended && !form.error()) { <p role="status">{{ t('login.ended') }}</p> }
        <app-field [label]="t('login.name')"><input name="username" [(ngModel)]="userName" autocomplete="username" autocapitalize="none" spellcheck="false" dir="ltr" required maxlength="256" autofocus /></app-field>
        <app-field [label]="t('login.password')"><input name="password" type="password" [(ngModel)]="password" autocomplete="current-password" dir="ltr" required maxlength="128" /></app-field>
        @if (form.error()) { <p class="form-error" role="alert"><app-icon name="warn" /> {{ t(form.error()) }}</p> }
        <button class="btn big" [disabled]="form.busy() || !userName().trim() || !password()">{{ t(form.busy() ? 'working' : 'login.submit') }}</button>
        @if (session.canEmail()) { <a class="link" routerLink="/forgot-password" [state]="{ login: userName().trim() }">{{ t('forgot.link') }}</a> }
        @else { <small class="link">{{ t('forgot.ask_owner') }}</small> }
      </form>
    </app-auth>`,
})
export class LoginPage {
  readonly session = inject(Session);
  private readonly router = inject(Router);
  readonly t = inject(I18n).t;
  readonly ended = inject(ActivatedRoute).snapshot.queryParams['ended'];
  readonly userName = signal('');
  readonly password = signal('');
  readonly form = formState();

  constructor() { if (this.session.user()) void this.router.navigateByUrl('/'); }

  async submit() {
    if (await this.form.run(() => this.session.signIn(this.userName().trim(), this.password()))) await this.router.navigateByUrl('/');
    else this.password.set('');
  }
}

/** Replacing a temporary password. Nothing else opens until it is done. */
@Component({
  selector: 'app-password',
  imports: [AUTH_UI, FORM_UI],
  template: `
    <app-auth>
      <form (ngSubmit)="submit()">
        <div class="welcome"><img src="brand/logo.webp" alt="" width="88" height="88" /><h1>{{ t('password.change') }}</h1><p>{{ t('password.forced') }}</p></div>
        <input class="sr" name="username" autocomplete="username" [value]="session.user()?.userName ?? ''" tabindex="-1" aria-hidden="true" readonly />
        <app-field [label]="t('password.current')"><input name="current" type="password" [(ngModel)]="current" autocomplete="current-password" dir="ltr" required maxlength="128" /></app-field>
        <app-new-password />
        @if (form.error()) { <p class="form-error" role="alert"><app-icon name="warn" /> {{ t(form.error()) }}</p> }
        <button class="btn big" [disabled]="form.busy()">{{ t(form.busy() ? 'working' : 'save') }}</button>
        <button type="button" class="btn ghost" (click)="session.signOut()">{{ t('signout') }}</button>
      </form>
    </app-auth>`,
})
export class PasswordPage {
  readonly session = inject(Session);
  private readonly router = inject(Router);
  readonly t = inject(I18n).t;
  readonly current = signal('');
  readonly fields = viewChild.required(NewPassword);
  readonly form = formState();

  constructor() { if (!this.session.user()?.mustChangePassword) void this.router.navigateByUrl('/account'); }

  async submit() {
    const problem = this.fields().problem(this.current());
    if (problem) return this.form.error.set(problem);
    if (await this.form.run(() => this.session.changePassword(this.current(), this.fields().next()))) await this.router.navigateByUrl('/');
  }
}
