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
    const apply = () => dispatchEvent(new Event('khayaal:theme'));
    // The whole page fades from one theme to the other, where the browser can do that.
    if ('startViewTransition' in document) document.startViewTransition(apply); else apply();
  }
}

function saved(): ThemeChoice { return THEMES.find((t) => t === localStorage.getItem(KEY)) ?? 'dark'; }
