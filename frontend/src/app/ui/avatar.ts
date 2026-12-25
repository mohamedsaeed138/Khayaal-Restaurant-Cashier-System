import { Component, computed, input } from '@angular/core';

/** The first letters of a name. The name itself is always written beside it. */
@Component({ selector: 'app-avatar', host: { class: 'avatar', 'aria-hidden': 'true' }, template: '{{ letters() }}' })
export class Avatar {
  readonly name = input.required<string>();
  readonly letters = computed(() => this.name().trim().split(/\s+/).slice(0, 2).map((word) => [...word][0] ?? '').join('\u200c').toLocaleUpperCase());
}
