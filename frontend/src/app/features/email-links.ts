import { Location } from '@angular/common';
import { Component, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Api } from '../core/api';
import { I18n } from '../core/i18n';
import { Session } from '../core/session';
import { FORM_UI } from '../ui';
import { AUTH_UI, NewPassword, formState } from '../ui/auth';

export interface EmailLink { userId: number; email: string; token: string }

/** Reads the part of an emailed link after "#". The router has already decoded it, so "+" and "&" are real characters here. */
export function parseLink(fragment: string | null): EmailLink | null {
  const m = /^user=(\d+)(?:&email=(.+))?&token=(.+)$/.exec(fragment ?? '');
  return m && { userId: +m[1], email: m[2] ?? '', token: m[3] };
}

/** Takes the secret out of the address bar at once, so it is not left in the history or on a shared screen. */
function emailLink(changed: () => void) {
  const link = signal<EmailLink | null>(null), location = inject(Location);
  inject(ActivatedRoute).fragment.pipe(takeUntilDestroyed()).subscribe((fragment) => {
    if (!fragment) return;
    link.set(parseLink(fragment));
    changed();
    location.replaceState(location.path());
  });
  return link;
}

@Component({
  selector: 'app-forgot',
  imports: [AUTH_UI, FORM_UI, RouterLink],
  template: `
    <app-auth>
      <form (ngSubmit)="submit()">
        @if (session.canEmail() === false) { <h1>{{ t('forgot.title') }}</h1><p>{{ t('forgot.ask_owner') }}</p> }
        @else if (sent()) { <app-message [page]="true" kind="mail" [heading]="t('forgot.sent.title')" [text]="t('forgot.sent')" /><small>{{ t('forgot.sent.hint') }}</small> }
        @else {
          <h1>{{ t('forgot.title') }}</h1><p>{{ t('forgot.text') }}</p>
          <app-field [label]="t('login.name')"><input name="username" [(ngModel)]="login" autocomplete="username" autocapitalize="none" spellcheck="false" dir="ltr" required maxlength="256" autofocus /></app-field>
          @if (form.error()) { <app-message kind="bad" [heading]="form.heading()" [text]="t(form.error())" /> }
          <button class="btn big" [disabled]="form.busy() || !login().trim()">{{ t(form.busy() ? 'working' : 'forgot.send') }}</button>
        }
        <a class="link" routerLink="/login">{{ t('login.back') }}</a>
      </form>
    </app-auth>`,
})
export class ForgotPage {
  private readonly api = inject(Api);
  readonly session = inject(Session);
  readonly t = inject(I18n).t;
  readonly login = signal<string>(history.state?.login ?? '');
  readonly sent = signal(false);
  readonly form = formState();
  async submit() { this.sent.set(await this.form.run(() => this.api.post('auth/forgot-password', { login: this.login().trim() }))); }
}

@Component({
  selector: 'app-reset',
  imports: [AUTH_UI, FORM_UI, RouterLink],
  template: `
    <app-auth>
      <form (ngSubmit)="submit()">
        @if (done()) { <app-message [page]="true" kind="good" [heading]="t('reset.done.title')" [text]="t('reset.done')" /><a class="btn big" routerLink="/login">{{ t(session.user() ? 'continue' : 'login.submit') }}</a> }
        @else if (!link()) { <app-message [page]="true" kind="bad" [heading]="t('link.missing.title')" [text]="t('link.missing')" /><a class="btn big" routerLink="/forgot-password">{{ t('link.new') }}</a> }
        @else {
          <h1>{{ t('reset.title') }}</h1>
          <app-new-password />
          @if (form.error()) { <app-message kind="bad" [heading]="form.heading()" [text]="t(form.error())" /> }
          <button class="btn big" [disabled]="form.busy()">{{ t(form.busy() ? 'working' : 'save') }}</button>
          @if (form.error() === 'error.auth.link_invalid') { <a class="link" routerLink="/forgot-password">{{ t('link.new') }}</a> }
        }
      </form>
    </app-auth>`,
})
export class ResetPage {
  private readonly api = inject(Api);
  readonly session = inject(Session);
  readonly t = inject(I18n).t;
  readonly fields = viewChild(NewPassword);
  readonly done = signal(false);
  readonly form = formState();
  readonly link = emailLink(() => { this.done.set(false); this.form.error.set(''); });

  async submit() {
    const problem = this.fields()!.problem(), { userId, token } = this.link()!;
    if (problem) return this.form.error.set(problem);
    if (!(await this.form.run(() => this.api.post('auth/reset-password', { userId, token, newPassword: this.fields()!.next() })))) return;
    this.done.set(true);
    // Every session of this person has just ended, perhaps this browser's too.
    await this.session.refresh();
  }
}

/** Asks for a press, because mail scanners open links on their own. */
@Component({
  selector: 'app-confirm-email',
  imports: [AUTH_UI, FORM_UI, RouterLink],
  template: `
    <app-auth>
      <form (ngSubmit)="submit()">
        @if (done()) { <app-message [page]="true" kind="good" [heading]="t('confirm.done.title')" [text]="t('confirm.done')" /><a class="btn big" routerLink="/login">{{ t(session.user() ? 'continue' : 'login.submit') }}</a> }
        @else if (link()?.email) {
          <h1>{{ t('confirm.title') }}</h1><p>{{ t('confirm.text') }}</p><p class="big-text wrap"><bdi>{{ link()!.email }}</bdi></p>
          @if (form.error()) { <app-message kind="bad" [heading]="form.heading()" [text]="t(form.error())" /> }
          <button class="btn big" [disabled]="form.busy()">{{ t(form.busy() ? 'working' : 'confirm.action') }}</button>
        }
        @else { <app-message [page]="true" kind="bad" [heading]="t('link.missing.title')" [text]="t('confirm.missing')" /><a class="btn big" routerLink="/login">{{ t(session.user() ? 'continue' : 'login.submit') }}</a> }
      </form>
    </app-auth>`,
})
export class ConfirmEmailPage {
  private readonly api = inject(Api);
  readonly session = inject(Session);
  readonly t = inject(I18n).t;
  readonly done = signal(false);
  readonly form = formState();
  readonly link = emailLink(() => { this.done.set(false); this.form.error.set(''); });

  async submit() {
    if (!(await this.form.run(() => this.api.post('auth/confirm-email', this.link())))) return;
    this.done.set(true);
    await this.session.refresh();
  }
}
