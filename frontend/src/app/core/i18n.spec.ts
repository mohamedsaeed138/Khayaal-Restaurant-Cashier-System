import { TestBed } from '@angular/core/testing';
import { SETTINGS } from '../../testing';
import { I18n } from './i18n';

describe('I18n', () => {
  let i18n: I18n;
  beforeEach(() => {
    localStorage.clear();
    vi.stubGlobal('fetch', async (url: string) => ({ ok: true, json: async () => ({ hi: url.includes('ar') ? 'أهلا {name}' : 'Hi {name}' }) }));
    i18n = TestBed.inject(I18n);
    i18n.settings.set(SETTINGS);
  });
  afterEach(() => vi.unstubAllGlobals());

  it('changes text and direction together', async () => {
    const switching = i18n.use('ar');
    expect(document.documentElement.dir).not.toBe('rtl');
    await switching;
    expect([document.documentElement.dir, document.documentElement.lang, i18n.t('hi', { name: 'x' })]).toEqual(['rtl', 'ar', 'أهلا x']);
    await i18n.use('en');
    expect([document.documentElement.dir, i18n.t('hi', { name: 'x' })]).toEqual(['ltr', 'Hi x']);
  });

  it('shows money in the currency it was made in', async () => {
    await i18n.use('en');
    expect(i18n.money(1234.5)).toBe('1,234.50\u00a0EGP');
    expect(i18n.money(2, 'KWD')).toBe('2.000\u00a0KWD');
    await i18n.use('ar');
    expect(i18n.money(5)).toBe('5.00\u00a0ج.م');
  });
});
