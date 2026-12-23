import { DIALOG_DATA } from '@angular/cdk/dialog';
import { Component, ElementRef, afterNextRender, inject, signal, viewChild } from '@angular/core';
import { Api } from '../core/api';
import { I18n } from '../core/i18n';
import { BillDetail } from '../core/models';
import { FORM_UI } from '../ui';

/** The original receipt, without its VAT line. Shown on screen first, then printed 80 mm wide. */
@Component({
  selector: 'app-receipt',
  imports: [FORM_UI],
  template: `
    <app-dialog [heading]="t('receipt.title', { id: data.number })">
      @if (detail(); as d) {
        <div class="receipt" #paper>
          <h3>Khayaal</h3>
          @if (d.bill.isVoided) { <p class="voided">{{ t('bill.voided') }}</p> }
          <dl>
            <dt>{{ t('receipt.serial') }}</dt><dd>{{ d.bill.number }}</dd>
            <dt>{{ t('receipt.cashier') }}</dt><dd><bdi>{{ d.bill.cashierName }}</bdi></dd>
            <dt>{{ t('date') }}</dt><dd>{{ i18n.dateTime(d.bill.atUtc) }}</dd>
          </dl>
          <table>
            <thead><tr><th>{{ t('name') }}</th><th class="num">{{ t('receipt.price') }}</th><th class="num">{{ t('receipt.qty') }}</th><th class="num">{{ t('receipt.subtotal') }}</th></tr></thead>
            <tbody>@for (l of d.lines; track $index) { <tr><td><bdi>{{ l.itemName }}</bdi></td><td class="num">{{ plain(l.unitPrice, d.bill.currencyCode) }}</td><td class="num">{{ l.quantity }}</td><td class="num">{{ plain(l.lineTotal, d.bill.currencyCode) }}</td></tr> }</tbody>
          </table>
          <p class="total"><span>{{ t('total') }}</span><span>{{ i18n.money(d.bill.total, d.bill.currencyCode) }}</span></p>
          <p class="change"><span>{{ t('payment') }}</span><span>{{ t('pay.' + d.bill.paymentMethod) }}</span></p>
          @if (d.cashReceived !== null) {
            <p class="change"><span>{{ t('cash.received') }}</span><span>{{ i18n.money(d.cashReceived, d.bill.currencyCode) }}</span></p>
            <p class="change"><span>{{ t('cash.change') }}</span><span>{{ i18n.money(d.changeDue ?? 0, d.bill.currencyCode) }}</span></p>
          }
          <p class="bye">{{ t('receipt.bye') }}</p>
        </div>
      }
      <button foot type="button" class="btn" [disabled]="!detail()" (click)="print()"><app-icon name="print" /> {{ t('print') }}</button>
    </app-dialog>`,
})
export class ReceiptDialog {
  private readonly api = inject(Api);
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly data = inject<{ id: number; number: number; print?: boolean }>(DIALOG_DATA);
  readonly detail = signal<BillDetail | null>(null);
  private readonly paper = viewChild<ElementRef<HTMLElement>>('paper');
  /** Amounts in the table have no symbol; the narrow paper has no room and the total names the currency. */
  readonly plain = (value: number, code: string) => this.i18n.money(value, code).split('\u00a0')[0];

  constructor() {
    afterNextRender(async () => {
      this.detail.set(await this.api.get<BillDetail>(`bills/${this.data.id}`));
      if (this.data.print) setTimeout(() => this.print());
    });
  }

  print() {
    // One page exactly as long as the receipt, so the printer feeds no blank paper.
    const height = Math.ceil((this.paper()!.nativeElement.offsetHeight * 25.4) / 96) + 6;
    const style = document.createElement('style');
    style.textContent = `@page { size: 80mm ${height}mm; margin: 0; }`;
    document.head.append(style);
    window.print();
    style.remove();
  }
}
