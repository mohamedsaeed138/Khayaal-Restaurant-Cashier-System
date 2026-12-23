import { signal } from '@angular/core';
import { Settings } from './app/core/models';

export const SETTINGS: Settings = {
  currency: { code: 'EGP', symbol: 'EGP', symbolAr: 'ج.م', decimals: 2 },
  currencies: [{ code: 'EGP', symbol: 'EGP', symbolAr: 'ج.م', decimals: 2 }, { code: 'KWD', symbol: 'KWD', symbolAr: 'د.ك', decimals: 3 }],
};

/** An API whose answers the test releases by hand, to check what happens when they arrive out of order. */
export class FakeApi {
  readonly reachable = signal(true);
  readonly calls: { path: string; params: Record<string, unknown>; answer: (body: unknown) => void; fail: (e: unknown) => void }[] = [];
  onSignedOut = () => {};
  get(path: string, params: Record<string, unknown> = {}) { return new Promise((answer, fail) => this.calls.push({ path, params, answer, fail })); }
  post = this.get; put = this.get; delete = this.get;
}
export const settle = () => new Promise((r) => setTimeout(r));
