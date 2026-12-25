import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { I18n } from '../../core/i18n';
import { MenuItem, OrderDraft } from '../../core/models';
import { DEVICE, read } from '../../core/session';

interface Saved { key: string; lines: Record<number, number> }

/**
 * The order being built. It is kept on the device, so a refresh or lost connection does not lose it.
 * Its key stays the same until it is saved, which is what makes pressing Save twice harmless.
 */
@Injectable()
export class Order {
  private readonly i18n = inject(I18n);
  private readonly saved = signal(saved());
  readonly menu = signal<MenuItem[]>([]);
  readonly lines = computed(() => {
    const items = new Map(this.menu().map((i) => [i.id, i]));
    return Object.entries(this.saved().lines).flatMap(([id, quantity]) => {
      const item = items.get(+id);
      return item ? [{ item, quantity, total: this.round(item.price * quantity) }] : [];
    });
  });
  readonly total = computed(() => this.round(this.lines().reduce((sum, l) => sum + l.total, 0)));
  readonly count = computed(() => this.lines().reduce((sum, l) => sum + l.quantity, 0));
  readonly quantity = (id: number) => this.saved().lines[id] ?? 0;

  constructor() {
    // Two windows on one till show one order. The shared key keeps it one bill, whichever window saves it.
    const follow = (e: StorageEvent) => { if (e.key === DEVICE.order || e.key === null) this.saved.set(saved()); };
    addEventListener('storage', follow);
    inject(DestroyRef).onDestroy(() => removeEventListener('storage', follow));
  }

  set(id: number, quantity: number) {
    const lines = { ...this.saved().lines };
    const whole = Math.min(1000, Math.floor(quantity));
    if (whole > 0) lines[id] = whole; else delete lines[id];
    this.write({ ...this.saved(), lines });
  }
  add(id: number, by = 1) { this.set(id, this.quantity(id) + by); }
  clear() { this.write(empty()); }
  renewKey() { this.write({ ...this.saved(), key: crypto.randomUUID() }); }

  /** Drops items no longer sold. Returns true when something was removed. */
  prune() {
    const ids = new Set(this.menu().map((i) => String(i.id)));
    const kept = Object.entries(this.saved().lines).filter(([id]) => ids.has(id));
    if (kept.length === Object.keys(this.saved().lines).length) return false;
    this.write({ ...this.saved(), lines: Object.fromEntries(kept) });
    return true;
  }

  draft(): OrderDraft {
    return { idempotencyKey: this.saved().key, lines: this.lines().map((l) => ({ menuItemId: l.item.id, quantity: l.quantity })) };
  }

  private write(saved: Saved) {
    this.saved.set(saved);
    localStorage.setItem(DEVICE.order, JSON.stringify(saved));
  }
  // Prices are decimals but numbers here are binary: 0.1 + 0.2 must still be 0.3.
  private round(value: number) { const f = 10 ** (this.i18n.currency()?.decimals ?? 2); return Math.round(value * f + 1e-6) / f; }
}

const empty = (): Saved => ({ key: crypto.randomUUID(), lines: {} });
const saved = () => read<Saved>(DEVICE.order) ?? empty();
