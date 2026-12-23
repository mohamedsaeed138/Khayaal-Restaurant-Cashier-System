import { CdkMenu, CdkMenuItemRadio, CdkMenuTrigger } from '@angular/cdk/menu';
import { Component, computed, inject } from '@angular/core';
import { I18n } from '../core/i18n';
import { Lang } from '../core/models';
import { Session } from '../core/session';
import { THEMES, Theme, ThemeChoice } from '../core/theme';
import { Icon, IconName } from './icon';

export const LANGUAGES: { value: Lang; name: string }[] = [{ value: 'en', name: 'English' }, { value: 'ar', name: 'العربية' }];
export const THEME_OPTIONS = THEMES.map((value) => ({ value, icon: ({ light: 'sun', dark: 'moon', system: 'screen' } satisfies Record<ThemeChoice, IconName>)[value] }));

@Component({
  selector: 'app-theme-picker',
  imports: [CdkMenu, CdkMenuItemRadio, CdkMenuTrigger, Icon],
  template: `
    <button type="button" class="icon-btn" [cdkMenuTriggerFor]="menu" [attr.aria-label]="t('theme') + ': ' + t('theme.' + theme.choice())" [title]="t('theme')"><app-icon [name]="icon()" /></button>
    <ng-template #menu><div class="menu" cdkMenu [attr.aria-label]="t('theme')">
      @for (o of options; track o.value) {
        <button type="button" cdkMenuItemRadio [cdkMenuItemChecked]="theme.choice() === o.value" (cdkMenuItemTriggered)="theme.use(o.value)"><app-icon [name]="o.icon" /> {{ t('theme.' + o.value) }} @if (theme.choice() === o.value) { <app-icon class="on" name="check" /> }</button>
      }
    </div></ng-template>`,
})
export class ThemePicker {
  readonly t = inject(I18n).t;
  readonly theme = inject(Theme);
  readonly options = THEME_OPTIONS;
  readonly icon = computed(() => THEME_OPTIONS.find((o) => o.value === this.theme.choice())!.icon);
}

/** Each language in its own script, so people find theirs whatever the page shows now. The menu closes before the direction flips. */
@Component({
  selector: 'app-language-picker',
  imports: [CdkMenu, CdkMenuItemRadio, CdkMenuTrigger, Icon],
  template: `
    <button type="button" class="btn ghost pill-btn" [cdkMenuTriggerFor]="menu" [attr.aria-label]="t('language') + ': ' + name()"><app-icon name="globe" /> {{ name() }} <app-icon class="caret" name="down" /></button>
    <ng-template #menu><div class="menu" cdkMenu [attr.aria-label]="t('language')">
      @for (l of languages; track l.value) {
        <button type="button" cdkMenuItemRadio [lang]="l.value" [cdkMenuItemChecked]="i18n.lang() === l.value" (cdkMenuItemTriggered)="session.setLanguage(l.value)">{{ l.name }} @if (i18n.lang() === l.value) { <app-icon class="on" name="check" /> }</button>
      }
    </div></ng-template>`,
})
export class LanguagePicker {
  readonly i18n = inject(I18n);
  readonly session = inject(Session);
  readonly t = this.i18n.t;
  readonly languages = LANGUAGES;
  readonly name = computed(() => LANGUAGES.find((l) => l.value === this.i18n.lang())!.name);
}
