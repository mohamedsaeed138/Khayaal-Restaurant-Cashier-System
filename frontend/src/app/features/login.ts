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
        <h1>{{ t('login.submit') }}</h1>
        @if (form.error()) { <app-message kind="bad" [heading]="form.heading()" [text]="t(form.error())" /> }
        @else if (ended) { <app-message kind="info" [heading]="t('login.ended.title')" [text]="t('login.ended')" /> }
        <app-field [label]="t('login.name')"><input name="username" [(ngModel)]="userName" autocomplete="username" autocapitalize="none" spellcheck="false" dir="ltr" required maxlength="256" autofocus /></app-field>
        <app-field [label]="t('login.password')"><span class="secret"><input #box name="password" type="password" [(ngModel)]="password" [attr.aria-label]="t('login.password')" autocomplete="current-password" autocapitalize="none" spellcheck="false" dir="ltr" required maxlength="128" /><app-eye [for]="box" /></span></app-field>
        <button class="btn big" [disabled]="form.busy() || !userName().trim() || !password()">{{ t(form.busy() ? 'working' : 'login.submit') }}</button>
        @if (session.canEmail() !== false) { <a class="link" routerLink="/forgot-password" [state]="{ login: userName().trim() }">{{ t('forgot.link') }}</a> }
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

  constructor() { if (this.session.user()) void this.router.navigateByUrl('/', { replaceUrl: true }); }

  async submit() {
    if (await this.form.run(() => this.session.signIn(this.userName().trim(), this.password()))) await this.router.navigateByUrl('/', { replaceUrl: true });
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
        <h1>{{ t('password.first') }}</h1>
        <p>{{ t('password.forced') }}</p>
        @if (form.error()) { <app-message kind="bad" [heading]="form.heading()" [text]="t(form.error())" /> }
        <input class="sr" name="username" autocomplete="username" [value]="session.user()?.userName ?? ''" tabindex="-1" aria-hidden="true" readonly />
        <app-field [label]="t('password.given')"><span class="secret"><input #currentBox name="current" type="password" [(ngModel)]="current" autocomplete="current-password" dir="ltr" required maxlength="128" [attr.aria-label]="t('password.given')" autocapitalize="none" spellcheck="false" /><app-eye [for]="currentBox" /></span></app-field>
        <app-new-password />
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
    if (await this.form.run(() => this.session.changePassword(this.current(), this.fields().next()))) await this.router.navigateByUrl('/', { replaceUrl: true });
  }
}
