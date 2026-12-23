import { Injectable, signal } from '@angular/core';

export const THEMES = ['light', 'dark', 'system'] as const;
export type ThemeChoice = (typeof THEMES)[number];
const KEY = 'khayaal.theme';

/** Remembers the choice for this device, whoever is signed in. `public/theme.js` is what applies it. */
@Injectable({ providedIn: 'root' })
export class Theme {
  readonly choice = signal(saved());

  constructor() { addEventListener('storage', () => this.choice.set(saved())); }

  use(choice: ThemeChoice) {
    localStorage.setItem(KEY, choice);
    this.choice.set(choice);
    dispatchEvent(new Event('khayaal:theme'));
  }
}

function saved(): ThemeChoice { return THEMES.find((t) => t === localStorage.getItem(KEY)) ?? 'dark'; }
