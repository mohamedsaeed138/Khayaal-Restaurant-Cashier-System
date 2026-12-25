import { Component, computed, input } from '@angular/core';

const PATHS = {
  home: 'M3 11l9-8 9 8M5 9.5V21h5v-6h4v6h5V9.5',
  booking: 'M4 5h16v16H4zM4 10h16M8 3v4M16 3v4M9 15l2 2 4-4',
  raw: 'M12 3l9 5v8l-9 5-9-5V8zM3 8l9 5 9-5M12 13v8',
  relations: 'M9 7a3 3 0 1 1-6 0 3 3 0 0 1 6 0zM21 17a3 3 0 1 1-6 0 3 3 0 0 1 6 0zM9 7h5a4 4 0 0 1 4 4v3M15 17h-5a4 4 0 0 1-4-4v-3',
  bills: 'M6 2h12v20l-3-2-3 2-3-2-3 2zM9 7h6M9 11h6M9 15h4',
  purchases: 'M3 4h2l2.5 12h10L20 7H6M10 20a1 1 0 1 1-2 0 1 1 0 0 1 2 0zM18 20a1 1 0 1 1-2 0 1 1 0 0 1 2 0z',
  best: 'M4 20V10M10 20V4M16 20v-7M22 20H2',
  credits: 'M12 21C5 15 3 12 3 8.500a4.500 4.500 0 0 1 9-1 4.500 4.500 0 0 1 9 1c0 3.500-2 6.500-9 12.500z',
  users: 'M13 7a4 4 0 1 1-8 0 4 4 0 0 1 8 0zM2 21c0-4 3-7 7-7s7 3 7 7M16 3.500a4 4 0 0 1 0 7M18 14.500c2.500 1 4 3.500 4 6.500',
  audit: 'M12 3l8 3v6c0 5-3.500 8-8 9-4.500-1-8-4-8-9V6zM9 12l2 2 4-4',
  logs: 'M5 3h14v18H5zM8 8l2 2-2 2M12 13h4M8 17h8',
  settings: 'M4 7h9M17 7h3M4 17h3M11 17h9M15 9a2 2 0 1 0 0-4 2 2 0 0 0 0 4zM9 19a2 2 0 1 0 0-4 2 2 0 0 0 0 4z',
  plus: 'M12 5v14M5 12h14', minus: 'M5 12h14', close: 'M6 6l12 12M18 6L6 18', check: 'M5 13l4 4L19 7',
  search: 'M17 10a7 7 0 1 1-14 0 7 7 0 0 1 14 0zM21 21l-6-6',
  more: 'M12 5.500v.01M12 12v.01M12 18.500v.01',
  edit: 'M4 20h4L19 9l-4-4L4 16zM13 7l4 4', trash: 'M4 7h16M9 7V4h6v3M6 7l1 14h10l1-14M10 11v6M14 11v6',
  restore: 'M4 12a8 8 0 1 0 3-6.200L4 8M4 3v5h5', print: 'M7 8V3h10v5M7 17H4V8h16v9h-3M7 14h10v7H7z',
  download: 'M12 3v12M7 10l5 5 5-5M4 21h16', history: 'M12 7v5l3 3M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0z',
  void: 'M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0zM5.600 5.600l12.800 12.800', warn: 'M12 3l10 18H2zM12 10v5M12 18v.01',
  offline: 'M3 3l18 18M8.500 15.500a5 5 0 0 1 7 0M5 12a10 10 0 0 1 5-2.700M19 12a10 10 0 0 0-3-2.100M2 8.500a15 15 0 0 1 4-2.600M22 8.500A15 15 0 0 0 11 5M12 19v.01',
  key: 'M14 10a5 5 0 1 1-10 0 5 5 0 0 1 10 0zM13 13l8 8M17 17l2-2', out: 'M10 4H4v16h6M15 8l4 4-4 4M19 12H9',
  user: 'M16 8a4 4 0 1 1-8 0 4 4 0 0 1 8 0zM4 21c0-4 3.500-7 8-7s8 3 8 7',
  image: 'M4 4h16v16H4zM4 16l5-5 4 4 3-3 4 4M15.500 9a1 1 0 1 1-2 0 1 1 0 0 1 2 0z', stock: 'M7 4v13M3 8l4-4 4 4M17 20V7M13 16l4 4 4-4', next: 'M9 5l7 7-7 7', down: 'M6 9l6 6 6-6',
  back: 'M19 12H5M11 6l-6 6 6 6', forward: 'M5 12h14M13 6l6 6-6 6', reload: 'M20 12a8 8 0 1 1-2.400-5.700L20 8.500M20 3.500v5h-5',
  globe: 'M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0zM3 12h18M12 3c3 3 4 6 4 9s-1 6-4 9c-3-3-4-6-4-9s1-6 4-9z',
  sun: 'M16 12a4 4 0 1 1-8 0 4 4 0 0 1 8 0zM12 2v2M12 20v2M2 12h2M20 12h2M5 5l1.400 1.400M17.600 17.600L19 19M5 19l1.400-1.400M17.600 6.400L19 5',
  moon: 'M20 14.500A8.500 8.500 0 0 1 9.500 4a8.500 8.500 0 1 0 10.500 10.500z', screen: 'M3 4h18v12H3zM8 21h8M12 16v5', mail: 'M3 5h18v14H3zM3 7l9 6 9-6', prev: 'M15 5l-7 7 7 7',
  menu: 'M4 6h16M4 12h16M4 18h16', eye: 'M2 12c3-5 6-7 10-7s7 2 10 7c-3 5-6 7-10 7s-7-2-10-7zM15 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0z', hide: 'M4 4l16 16M9.500 5.300A10 10 0 0 1 12 5c4 0 7 2 10 7a18 18 0 0 1-3 3.700M6 7.300A17 17 0 0 0 2 12c3 5 6 7 10 7a10 10 0 0 0 4.500-1M10 10a3 3 0 0 0 4 4',
} as const;
export type IconName = keyof typeof PATHS;

@Component({
  selector: 'app-icon',
  template: `<svg viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path [attr.d]="path()" /></svg>`,
  host: { '[class.dots]': `name() === 'more'`, '[class.flip]': `['next', 'prev', 'out', 'back', 'forward'].includes(name())` },
})
export class Icon {
  readonly name = input.required<IconName>();
  protected readonly path = computed(() => PATHS[this.name()]);
}
