import { Directionality } from '@angular/cdk/bidi';
import { DOCUMENT, Injectable, computed, inject, signal } from '@angular/core';
import { Currency, Lang, Settings } from './models';

export type Args = Record<string, string | number>;

@Injectable({ providedIn: 'root' })
export class I18n {
  private readonly document = inject(DOCUMENT);
  private readonly directionality = inject(Directionality);
  private readonly loaded = new Map<Lang, Record<string, string>>();
  private readonly texts = signal<Record<string, string>>({});
  readonly lang = signal<Lang>('en');
  readonly settings = signal<Settings | null>(null);
  readonly currency = computed(() => this.settings()?.currency ?? null);
  // Western digits in both languages, so amounts match the keypad and the receipt.
  private readonly locale = computed(() => (this.lang() === 'ar' ? 'ar-EG-u-nu-latn' : 'en-GB'));

  saved(): Lang { return localStorage.getItem('khayaal.lang') === 'ar' ? 'ar' : 'en'; }

  /** Loads the whole language first, then switches text and direction together. */
  async use(lang: Lang) {
    if (!this.loaded.has(lang)) {
      const response = await fetch(`i18n/${lang}.json`);
      if (!response.ok) throw new Error(`Could not load language ${lang}`);
      this.loaded.set(lang, await response.json());
    }
    this.texts.set(this.loaded.get(lang)!);
    this.lang.set(lang);
    const dir = lang === 'ar' ? 'rtl' : 'ltr';
    Object.assign(this.document.documentElement, { lang, dir });
    this.directionality.valueSignal.set(dir);
    localStorage.setItem('khayaal.lang', lang);
  }

  has(key: string) { return key in this.texts(); }

  /** Reads a signal, so templates calling it update when the language changes. */
  readonly t = (key: string, args?: Args): string => {
    const text = this.texts()[key] ?? key;
    return args ? text.replace(/\{(\w+)\}/g, (_, name) => String(args[name] ?? '')) : text;
  };

  readonly number = (value: number) => new Intl.NumberFormat(this.locale(), { maximumFractionDigits: 3 }).format(value);

  readonly money = (value: number, code?: string): string => {
    const c = this.find(code);
    const amount = new Intl.NumberFormat(this.locale(), { minimumFractionDigits: c.decimals, maximumFractionDigits: c.decimals }).format(value);
    return `${amount}\u00a0${this.lang() === 'ar' ? c.symbolAr : c.symbol}`;
  };

  readonly dateTime = (value: string | Date) => this.date(value, { dateStyle: 'medium', timeStyle: 'short' });
  readonly time = (value: string | Date) => this.date(value, { timeStyle: 'short' });
  readonly day = (value: string | Date) => this.date(value, { dateStyle: 'medium' });

  private date(value: string | Date, options: Intl.DateTimeFormatOptions) { return new Intl.DateTimeFormat(this.locale(), options).format(new Date(value)); }

  private find(code?: string): Currency {
    const s = this.settings();
    return (code && s?.currencies.find((c) => c.code === code)) || (!code && s?.currency) || { code: code ?? '', symbol: code ?? '', symbolAr: code ?? '', decimals: 2 };
  }
}
