import { Dialog, DialogRef, DIALOG_DATA } from '@angular/cdk/dialog';
import { ComponentType } from '@angular/cdk/portal';
import { Component, ElementRef, Injectable, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../core/api';
import { Args, I18n } from '../core/i18n';
import { Icon } from './icon';
import { errorKey } from './toasts';

/** The frame of every dialog. It runs `save`, shows its errors beside the fields, and warns before losing typed changes. */
@Component({
  selector: 'app-dialog',
  imports: [Icon, FormsModule],
  template: `
    <form class="dialog" [class.wide]="wide()" (ngSubmit)="submit()" (input)="dirty = true" (change)="dirty = true">
      <header>
        <h2 id="dialog-title">{{ heading() }}</h2>
        <button type="button" class="icon-btn" [attr.aria-label]="t('close')" (click)="close()"><app-icon name="close" /></button>
      </header>
      <div class="dialog-body"><ng-content /></div>
      @if (error(); as e) { <p class="form-error" role="alert" tabindex="-1"><app-icon name="warn" /> {{ message(e) }}</p> }
      <footer>
        <button type="button" class="btn ghost" (click)="close()">{{ t(save() ? 'cancel' : 'close') }}</button>
        <ng-content select="[foot]" />
        @if (save()) { <button type="submit" class="btn" [class.danger]="danger()" [disabled]="busy() || blocked()">{{ busy() ? t('working') : action() || t('save') }}</button> }
      </footer>
    </form>`,
})
export class DialogFrame {
  private readonly i18n = inject(I18n);
  private readonly dialogs = inject(Dialogs);
  private readonly ref = inject<DialogRef<unknown>>(DialogRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  readonly t = this.i18n.t;
  readonly heading = input.required<string>();
  readonly action = input('');
  readonly danger = input(false);
  readonly wide = input(false);
  readonly blocked = input(false);
  readonly save = input<() => Promise<unknown>>();
  readonly busy = signal(false);
  readonly error = signal<ApiError | null>(null);
  dirty = false;

  constructor() {
    this.ref.disableClose = true;
    this.ref.backdropClick.subscribe(() => this.close());
    this.ref.keydownEvents.subscribe((e) => { if (e.key === 'Escape') { e.preventDefault(); void this.close(); } });
  }

  async close() {
    if (this.busy()) return;
    if (this.dirty && this.save() && !(await this.dialogs.confirm({ title: 'discard.title', message: 'discard.message', action: 'discard.action' }))) return;
    this.ref.close();
  }

  async submit() {
    const save = this.save();
    if (!save || this.busy() || this.blocked()) return;
    this.busy.set(true);
    this.error.set(null);
    try { this.ref.close((await save()) ?? true); }
    catch (e) { if (!(e instanceof ApiError)) throw e; this.error.set(e); setTimeout(() => this.focusProblem()); }
    finally { this.busy.set(false); }
  }

  /** Disabling the pressed button dropped the focus, so put it where the problem is. */
  private focusProblem() {
    const form = this.host.nativeElement;
    const field = form.querySelector('.field-error')?.closest('label')?.querySelector<HTMLElement>('input, select, textarea');
    (field ?? form.querySelector<HTMLElement>('.form-error'))?.focus();
  }

  message(e: ApiError) {
    const text = this.t(errorKey(this.i18n, e));
    const names = Array.isArray(e.data) && e.data.every((d) => typeof d === 'string') ? ` (${e.data.join('، ')})` : '';
    return text + names + (e.status >= 500 && e.errorId ? ` ${this.t('error.code')} ${e.errorId}` : '');
  }
}

/** A labelled control. Inside a dialog it also shows the server's message for its field. */
@Component({
  selector: 'app-field',
  template: `
    <label>
      <span class="label">{{ label() }} @if (optional()) { <small>{{ t('optional') }}</small> }</span>
      <ng-content />
      @if (hint()) { <small class="hint">{{ hint() }}</small> }
      @for (code of codes(); track code) { <small class="field-error" role="alert">{{ text(code) }}</small> }
    </label>`,
})
export class Field {
  private readonly i18n = inject(I18n);
  private readonly frame = inject(DialogFrame, { optional: true });
  readonly t = this.i18n.t;
  readonly label = input.required<string>();
  readonly name = input('');
  readonly hint = input('');
  readonly optional = input(false);
  readonly codes = () => (this.name() && this.frame?.error()?.fields[this.name()]) || [];
  readonly text = (code: string) => this.t(this.i18n.has('invalid.' + code) ? 'invalid.' + code : 'invalid.other');
}

export interface Question { title: string; message: string; args?: Args; action?: string; danger?: boolean; save?: () => Promise<unknown> }
export interface ReasonQuestion extends Omit<Question, 'save'> { save: (reason: string, prepared: boolean) => Promise<unknown>; askPrepared?: boolean }

@Injectable({ providedIn: 'root' })
export class Dialogs {
  private readonly dialog = inject(Dialog);
  open<R>(component: ComponentType<unknown>, data?: unknown): Promise<R | undefined> {
    return firstValueFrom(this.dialog.open<R>(component, { data, ariaLabelledBy: 'dialog-title', backdropClass: 'backdrop', autoFocus: 'input, select, textarea, button[type=submit]' }).closed);
  }
  async confirm(q: Question) { return !!(await this.open(ConfirmDialog, q)); }
  async reason(q: ReasonQuestion) { return !!(await this.open(ReasonDialog, q)); }
}

@Component({
  selector: 'app-confirm',
  imports: [DialogFrame],
  template: `<app-dialog [heading]="t(q.title, q.args)" [action]="t(q.action ?? 'yes')" [danger]="q.danger ?? false" [save]="save"><p>{{ t(q.message, q.args) }}</p></app-dialog>`,
})
export class ConfirmDialog {
  readonly t = inject(I18n).t;
  readonly q = inject<Question>(DIALOG_DATA);
  readonly save = async () => { await this.q.save?.(); return true; };
}

@Component({
  selector: 'app-reason',
  imports: [DialogFrame, Field, FormsModule],
  template: `
    <app-dialog [heading]="t(q.title, q.args)" [action]="t(q.action ?? 'yes')" [danger]="q.danger ?? false" [save]="save" [blocked]="!reason().trim() || (!!q.askPrepared && prepared() === null)">
      <p>{{ t(q.message, q.args) }}</p>
      @if (q.askPrepared) {
        <fieldset class="choices">
          <legend>{{ t('void.prepared') }}</legend>
          <label class="choice"><input type="radio" name="prepared" [ngModel]="prepared()" (ngModelChange)="prepared.set($event)" [value]="false" /> <span><b>{{ t('void.no') }}</b><small>{{ t('void.no.hint') }}</small></span></label>
          <label class="choice"><input type="radio" name="prepared" [ngModel]="prepared()" (ngModelChange)="prepared.set($event)" [value]="true" /> <span><b>{{ t('void.yes') }}</b><small>{{ t('void.yes.hint') }}</small></span></label>
        </fieldset>
      }
      <app-field [label]="t('reason')" name="reason"><input name="reason" [ngModel]="reason()" (ngModelChange)="reason.set($event)" maxlength="200" required autocomplete="off" /></app-field>
    </app-dialog>`,
})
export class ReasonDialog {
  readonly t = inject(I18n).t;
  readonly q = inject<ReasonQuestion>(DIALOG_DATA);
  readonly reason = signal('');
  readonly prepared = signal<boolean | null>(null);
  readonly save = async () => { await this.q.save(this.reason().trim(), this.prepared() ?? false); return true; };
}
