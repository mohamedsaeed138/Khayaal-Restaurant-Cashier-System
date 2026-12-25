import { Component, inject } from '@angular/core';
import { I18n } from '../core/i18n';

const TEAM = ['Mohamed Saeed Gouda', 'Ahmed Atef Helmy', 'Ahmed Gharieb Mansour', 'Kareem Essam Saadallah', 'Hossam Waleed El Sayed', 'Mohamed Anwar Mohamed', 'Khaled Mohamed Saeed', 'Aml Rashwan Ahmed'];

@Component({
  selector: 'app-credits',
  host: { class: 'page' },
  styles: `
    header { text-align: center; display: grid; justify-items: center; gap: 8px; }
    ul { list-style: none; margin: 0; padding: 0; display: grid; gap: 18px; grid-template-columns: repeat(auto-fit, minmax(210px, 1fr)); max-width: 1100px; width: 100%; align-self: center; }
    header img { border-radius: var(--radius); }
    li { display: grid; justify-items: center; gap: 12px; text-align: center; } li img { border-radius: 50%; object-fit: cover; border: 3px solid var(--coral); }`,
  template: `
    <header><img src="brand/logo.svg" alt="" width="200" height="109" /><h2>{{ t('credits.title') }}</h2><p>{{ t('credits.text') }}</p></header>
    <ul>@for (p of team; track p.name) { <li class="card"><img [src]="p.photo" alt="" width="128" height="128" loading="lazy" /><b dir="ltr">{{ p.name }}</b></li> }</ul>`,
})
export class CreditsPage {
  readonly t = inject(I18n).t;
  readonly team = TEAM.map((name) => ({ name, photo: `team/${name.toLowerCase().replaceAll(' ', '-')}.webp` }));
}
