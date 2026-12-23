import { DIALOG_DATA } from '@angular/cdk/dialog';
import { Component, inject, signal } from '@angular/core';
import { Api } from '../../core/api';
import { I18n } from '../../core/i18n';
import { OrderDraft } from '../../core/models';
import { FORM_UI } from '../../ui';

export interface ApprovalAsk { action: 'Bills.Void' | 'Bills.StockOverride'; billId?: number; billNumber?: number; order?: OrderDraft }

/** A manager signs for one action on the cashier's screen. The cashier stays signed in. Gives the one-time token. */
@Component({
  selector: 'app-approval',
  imports: [FORM_UI],
  template: `
    <app-dialog [heading]="t('approval.title')" [action]="t('approval.action')" [save]="save" [blocked]="!userName().trim() || !password()">
      <p>{{ t(ask.action === 'Bills.Void' ? 'approval.void' : 'approval.stock', { id: ask.billNumber ?? '' }) }}</p>
      <app-field [label]="t('approval.user')" name="userName"><input name="approver" [ngModel]="userName()" (ngModelChange)="userName.set($event)" autocomplete="off" autocapitalize="none" dir="ltr" maxlength="256" /></app-field>
      <app-field [label]="t('login.password')" name="password"><input name="approver-password" type="password" [ngModel]="password()" (ngModelChange)="password.set($event)" autocomplete="one-time-code" dir="ltr" maxlength="128" /></app-field>
    </app-dialog>`,
})
export class ApprovalDialog {
  private readonly api = inject(Api);
  readonly t = inject(I18n).t;
  readonly ask = inject<ApprovalAsk>(DIALOG_DATA);
  readonly userName = signal('');
  readonly password = signal('');
  readonly save = async () => (await this.api.post<{ token: string }>('approvals', { action: this.ask.action, billId: this.ask.billId, order: this.ask.order, userName: this.userName().trim(), password: this.password() })).token;
}
