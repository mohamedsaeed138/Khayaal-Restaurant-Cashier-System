import { DIALOG_DATA } from '@angular/cdk/dialog';
import { Component, inject, signal } from '@angular/core';
import { Api } from '../core/api';
import { historyAction } from '../core/history';
import { I18n } from '../core/i18n';
import { ListState } from '../core/list-state';
import { Role, User } from '../core/models';
import { Session } from '../core/session';
import { FORM_UI, LIST_UI } from '../ui';
import { Dialogs } from '../ui/dialog';
import { Action } from '../ui/list';
import { Toasts } from '../ui/toasts';

const ROLES: Role[] = ['Owner', 'Manager', 'Cashier'];

@Component({
  selector: 'app-user-form',
  imports: [FORM_UI],
  template: `
    <app-dialog [heading]="t(reset ? 'user.reset' : user ? 'user.edit' : 'user.add')" [save]="save" [blocked]="blocked()">
      @if (!reset) {
        <app-field [label]="t('user.full_name')" name="fullName"><input name="fullName" [ngModel]="fullName()" (ngModelChange)="fullName.set($event)" maxlength="50" autocomplete="off" /></app-field>
        @if (!user) { <app-field [label]="t('login.user')" name="userName" [hint]="t('user.name.hint')"><input name="newUserName" [ngModel]="userName()" (ngModelChange)="userName.set($event)" maxlength="30" autocomplete="off" autocapitalize="none" dir="ltr" /></app-field> }
        <fieldset class="choices" [disabled]="user?.id === me"><legend>{{ t('role') }}</legend>
          @for (r of roles; track r) { <label class="choice"><input type="radio" name="role" [value]="r" [ngModel]="role()" (ngModelChange)="role.set($event)" /><span><b>{{ t('role.' + r) }}</b><small>{{ t('role.' + r + '.hint') }}</small></span></label> }
        </fieldset>
      }
      @if (reset || !user) { <app-field [label]="t('user.temporary')" name="password" [hint]="t('user.temporary.hint')"><input name="temporary" [ngModel]="password()" (ngModelChange)="password.set($event)" maxlength="128" autocomplete="off" autocapitalize="none" spellcheck="false" dir="ltr" /></app-field> }
    </app-dialog>`,
})
export class UserForm {
  private readonly api = inject(Api);
  readonly t = inject(I18n).t;
  readonly me = inject(Session).user()?.id;
  readonly roles = ROLES;
  private readonly data = inject<{ user?: User; reset?: boolean }>(DIALOG_DATA);
  readonly user = this.data.user;
  readonly reset = this.data.reset ?? false;
  readonly fullName = signal(this.user?.fullName ?? '');
  readonly userName = signal('');
  readonly role = signal<Role>(this.user?.role ?? 'Cashier');
  readonly password = signal('');
  readonly blocked = () => (this.reset || !this.user ? this.password().length < 8 : false) || (!this.reset && (!this.fullName().trim() || (!this.user && this.userName().trim().length < 3)));
  readonly save = () => {
    if (this.reset) return this.api.post(`users/${this.user!.id}/reset-password`, { password: this.password() });
    if (this.user) return this.api.put(`users/${this.user.id}`, { fullName: this.fullName(), role: this.role() });
    return this.api.post('users', { userName: this.userName().trim(), fullName: this.fullName(), role: this.role(), password: this.password() });
  };
}

@Component({
  selector: 'app-users',
  imports: [LIST_UI],
  host: { class: 'page' },
  template: `
    <div class="toolbar"><app-search [list]="list" /><app-pick [list]="list" key="role" [label]="t('role')" [options]="roles()" /><app-deleted [list]="list" />
      <app-clear [list]="list" />
      <div class="end"><button type="button" class="btn" (click)="edit()"><app-icon name="plus" /> {{ t('user.add') }}</button></div></div>
    <app-list [list]="list"><table>
      <thead><tr><th app-sort="name" [list]="list">{{ t('user.full_name') }}</th><th app-sort="username" [list]="list">{{ t('login.user') }}</th><th app-sort="role" [list]="list">{{ t('role') }}</th><th>{{ t('status') }}</th><th app-sort="created" [list]="list">{{ t('user.created') }}</th><th><span class="sr">{{ t('actions') }}</span></th></tr></thead>
      <tbody>@for (u of list.items(); track u.id) { <tr [class.off]="!u.isActive"><td><b><bdi>{{ u.fullName }}</bdi></b> @if (u.id === me) { <small>{{ t('user.you') }}</small> }</td><td><bdi>{{ u.userName }}</bdi> @if (u.email) { <br /><small><bdi>{{ u.email }}</bdi></small> }</td><td>{{ t('role.' + u.role) }}</td>
        <td><span class="pill" [class.good]="u.isActive" [class.bad]="!u.isActive">{{ t(u.isDeleted ? 'deleted' : u.isActive ? 'user.active' : 'user.inactive') }}</span> @if (u.isLocked) { <span class="pill warn">{{ t('user.locked') }}</span> } @if (u.mustChangePassword) { <span class="pill">{{ t('user.temp') }}</span> }</td>
        <td class="nowrap">{{ i18n.day(u.createdAtUtc) }}</td><td class="row-end"><app-actions [items]="actions(u)" [of]="u.fullName" /></td></tr> }</tbody>
    </table></app-list>`,
})
export class UsersPage {
  private readonly api = inject(Api);
  private readonly dialogs = inject(Dialogs);
  private readonly toasts = inject(Toasts);
  private readonly history = historyAction();
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly me = inject(Session).user()?.id;
  readonly roles = () => ROLES.map((value) => ({ value, label: this.t('role.' + value) }));
  readonly list = new ListState<User>('users', { sortBy: 'name' });

  actions(u: User): Action[] {
    const live = !u.isDeleted, other = live && u.id !== this.me, args = { name: u.fullName };
    return [
      { icon: 'edit', label: 'edit', run: () => this.edit(u), show: live },
      { icon: 'key', label: 'user.reset', run: () => this.after(this.dialogs.open(UserForm, { user: u, reset: true })), show: other },
      this.history('User', u.id),
      { icon: 'check', label: 'user.activate', run: () => this.after(this.api.post(`users/${u.id}/activate`).then(() => true)), show: other && !u.isActive },
      { icon: 'restore', label: 'restore', run: () => this.after(this.api.post(`users/${u.id}/restore`).then(() => true)), show: u.isDeleted },
      { icon: 'void', label: 'user.deactivate', danger: true, show: other && u.isActive, run: () => this.after(this.dialogs.confirm({ title: 'user.deactivate', message: 'user.deactivate.message', args, action: 'user.deactivate', danger: true, save: () => this.api.post(`users/${u.id}/deactivate`) })) },
      { icon: 'trash', label: 'archive', danger: true, show: other, run: () => this.after(this.dialogs.confirm({ title: 'archive.title', message: 'user.archive.message', args, action: 'archive', danger: true, save: () => this.api.delete(`users/${u.id}`) })) },
    ];
  }
  edit(user?: User) { return this.after(this.dialogs.open(UserForm, { user })); }
  private async after(done: Promise<unknown>) { if (await done) { this.toasts.show('saved'); await this.list.reload(); } }
}
