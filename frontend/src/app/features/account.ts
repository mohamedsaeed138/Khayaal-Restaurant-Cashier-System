import { Component, inject, signal, viewChild } from '@angular/core';
import { I18n } from '../core/i18n';
import { Session } from '../core/session';
import { FORM_UI } from '../ui';
import { Avatar } from '../ui/avatar';
import { AUTH_UI, NewPassword, formState } from '../ui/auth';
import { Toasts } from '../ui/toasts';

@Component({
  selector: 'app-account',
  imports: [AUTH_UI, Avatar, FORM_UI],
  host: { class: 'page' },
  styles: `
    .columns { display: grid; gap: var(--gap); grid-template-columns: repeat(auto-fit, minmax(min(100%, 340px), 1fr)); max-width: 980px; align-items: start; }
    .card { display: grid; gap: 16px; } .me { grid-column: 1 / -1; display: flex; flex-wrap: wrap; align-items: center; gap: 16px; }
    .me .avatar { width: 52px; height: 52px; font-size: 1.2rem; }
    .me h2, .me p { overflow-wrap: anywhere; } .now { overflow-wrap: anywhere; } .now b { display: block; }
    .waiting { padding: 10px 14px; border-radius: 10px; background: var(--tint); overflow-wrap: anywhere; }`,
  template: `
    @if (session.user(); as user) {
      <div class="columns">
        <section class="card me"><app-avatar [name]="user.fullName" /><div><h2><bdi>{{ user.fullName }}</bdi></h2><p><bdi>{{ user.userName }}</bdi> · {{ t('role.' + user.role) }}</p></div></section>

        <form class="card" (ngSubmit)="saveEmail()">
          <h2>{{ t('email') }}</h2>
          <p class="now">@if (user.email) { <b><bdi>{{ user.email }}</bdi></b> } @else { <b>{{ t('email.none') }}</b> } <small>{{ t('email.why') }}</small></p>
          @if (user.pendingEmail) { <p class="waiting" role="status">{{ t('email.waiting', { email: user.pendingEmail }) }}</p> }
          @if (session.canEmail()) {
            <input class="sr" name="username" autocomplete="username" [value]="user.userName" tabindex="-1" aria-hidden="true" readonly />
            <app-field [label]="t(user.email ? 'email.new' : 'email.yours')"><input name="email" type="email" [(ngModel)]="email" autocomplete="email" dir="ltr" required maxlength="256" /></app-field>
            <app-field [label]="t('password.current')" [hint]="t('email.password.hint')"><span class="secret"><input #proofBox name="proof" type="password" [(ngModel)]="proof" autocomplete="current-password" dir="ltr" required maxlength="128" [attr.aria-label]="t('password.current')" autocapitalize="none" spellcheck="false" /><app-eye [for]="proofBox" /></span></app-field>
            @if (emailForm.error()) { <p class="form-error" role="alert"><app-icon name="warn" /> {{ t(emailForm.error()) }}</p> }
            <button class="btn" [disabled]="emailForm.busy() || !email().trim() || !proof()">{{ t(emailForm.busy() ? 'working' : user.pendingEmail && user.pendingEmail === email().trim() ? 'email.resend' : 'email.send') }}</button>
          } @else { <p>{{ t('email.off') }}</p> }
        </form>

        <form class="card" (ngSubmit)="savePassword()">
          <h2>{{ t('password.change') }}</h2>
          <input class="sr" name="username" autocomplete="username" [value]="user.userName" tabindex="-1" aria-hidden="true" readonly />
          <app-field [label]="t('password.current')"><span class="secret"><input #currentBox name="current" type="password" [(ngModel)]="current" autocomplete="current-password" dir="ltr" required maxlength="128" [attr.aria-label]="t('password.current')" autocapitalize="none" spellcheck="false" /><app-eye [for]="currentBox" /></span></app-field>
          <app-new-password />
          @if (passwordForm.error()) { <p class="form-error" role="alert"><app-icon name="warn" /> {{ t(passwordForm.error()) }}</p> }
          <button class="btn" [disabled]="passwordForm.busy() || !current()">{{ t(passwordForm.busy() ? 'working' : 'save') }}</button>
        </form>
      </div>
    }`,
})
export class AccountPage {
  readonly session = inject(Session);
  private readonly toasts = inject(Toasts);
  readonly t = inject(I18n).t;
  readonly email = signal(this.session.user()?.pendingEmail ?? '');
  readonly proof = signal('');
  readonly current = signal('');
  readonly fields = viewChild.required(NewPassword);
  readonly emailForm = formState();
  readonly passwordForm = formState();

  // The address may have been confirmed in another tab since this page was loaded.
  constructor() { void this.session.refresh(); }

  async saveEmail() {
    if (await this.emailForm.run(() => this.session.changeEmail(this.email().trim(), this.proof()))) this.toasts.show('email.sent');
    this.proof.set('');
  }

  async savePassword() {
    const problem = this.fields().problem(this.current());
    if (problem) return this.passwordForm.error.set(problem);
    if (!(await this.passwordForm.run(() => this.session.changePassword(this.current(), this.fields().next())))) return;
    this.current.set('');
    this.fields().clear();
    this.toasts.show('password.changed');
  }
}
