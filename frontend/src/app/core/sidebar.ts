import { Injectable, signal } from '@angular/core';

const KEY = 'khayaal.sidebar';

/** How much room the sidebar takes: icons only, or none at all. Remembered for this device, like the theme. */
@Injectable({ providedIn: 'root' })
export class Sidebar {
  readonly compact = signal(saved('compact'));
  readonly hidden = signal(saved('hidden'));

  constructor() { addEventListener('storage', () => { this.compact.set(saved('compact')); this.hidden.set(saved('hidden')); }); }

  toggle(part: 'compact' | 'hidden') {
    this[part].update((on) => !on);
    localStorage.setItem(KEY, [this.compact() && 'compact', this.hidden() && 'hidden'].filter(Boolean).join(' '));
  }
}

function saved(part: string) { return (localStorage.getItem(KEY) ?? '').split(' ').includes(part); }
