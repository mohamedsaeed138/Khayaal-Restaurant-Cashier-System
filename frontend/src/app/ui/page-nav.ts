import { BreakpointObserver } from '@angular/cdk/layout';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';
import { I18n } from '../core/i18n';
import { Icon } from './icon';

interface Navigation extends EventTarget { canGoBack: boolean; canGoForward: boolean }

/** Back, forward and reload for the installed app, whose window has no browser buttons. A browser tab shows nothing here. */
@Component({
  selector: 'app-page-nav',
  imports: [Icon],
  host: { '[hidden]': '!installed()' },
  template: `
    @if (installed()) {
      <div role="group" [attr.aria-label]="t('page.nav')">
        <button type="button" class="icon-btn" [disabled]="!can().back" [attr.aria-label]="t('page.back')" [title]="t('page.back')" (click)="go(-1)"><app-icon name="back" /></button>
        <button type="button" class="icon-btn forward" [disabled]="!can().forward" [attr.aria-label]="t('page.forward')" [title]="t('page.forward')" (click)="go(1)"><app-icon name="forward" /></button>
        <button type="button" class="icon-btn" [attr.aria-label]="t('page.reload')" [title]="t('page.reload')" (click)="reload()"><app-icon name="reload" /></button>
      </div>
    }`,
  styles: `div { display: flex; } button:disabled { opacity: .35; } @media (max-width: 480px) { .forward { display: none; } }`,
})
export class PageNav {
  private readonly navigation = (globalThis as { navigation?: Navigation }).navigation;
  readonly t = inject(I18n).t;
  readonly installed = toSignal(inject(BreakpointObserver).observe('(display-mode: standalone)').pipe(map((s) => s.matches)), { initialValue: false });
  readonly can = signal(this.read());

  constructor() {
    const update = () => this.can.set(this.read());
    this.navigation?.addEventListener('currententrychange', update);
    inject(DestroyRef).onDestroy(() => this.navigation?.removeEventListener('currententrychange', update));
  }

  go(step: 1 | -1) { history.go(step); }
  /** The order is kept on the device, so it is still there afterwards. */
  reload() { location.reload(); }

  // An older browser cannot tell, so both stay on. Pressing one that leads nowhere does nothing.
  private read() { return { back: this.navigation?.canGoBack ?? true, forward: this.navigation?.canGoForward ?? true }; }
}
