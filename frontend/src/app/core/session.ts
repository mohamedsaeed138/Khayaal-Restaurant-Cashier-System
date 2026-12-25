import { Injectable, computed, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Api, ApiError } from './api';
import { I18n } from './i18n';
import { Lang, Session as User, Settings } from './models';

const KEY = 'khayaal.session', SETTINGS = 'khayaal.settings';
const EMAIL_PAGES = ['/forgot-password', '/reset-password', '/confirm-email'];
/** Everything saved on the device for the person signed in. Tills are shared, so signing out clears it. */
export const DEVICE = { menu: 'khayaal.menu', order: 'khayaal.order' };

@Injectable({ providedIn: 'root' })
export class Session {
  private readonly api = inject(Api);
  private readonly i18n = inject(I18n);
  private readonly router = inject(Router);
  readonly user = signal<User | null>(null);
  /** False when the server cannot send email, so an owner resets passwords by hand. Undefined until the server has answered. */
  readonly canEmail = signal<boolean | undefined>(undefined);
  private readonly permissions = computed(() => new Set(this.user()?.permissions ?? []));

  /** Hides what the person may not use. Only a convenience: the API decides. */
  readonly can = (permission: string) => this.permissions().has(permission);

  constructor() {
    this.api.onSignedOut = () => {
      if (!this.user()) return;
      this.set(null);
      void this.router.navigate(['/login'], { queryParams: { ended: 1 } });
    };
    addEventListener('storage', (e) => void this.follow(e.key));
  }

  async start() {
    await this.i18n.use(this.i18n.saved());
    try {
      await this.load();
    } catch (e) {
      // Without a connection the app still opens, with what this device already knew.
      if (!(e instanceof ApiError)) throw e;
      // A server in trouble must not leave a blank page: show the sign-in screen, which can try again.
      if (e.code !== 'offline') return;
      this.user.set(read<User>(KEY));
      this.i18n.settings.set(read<Settings>(SETTINGS));
    }
  }

  /** Asks the server again who is signed in. Without an answer, everything stays as it is. */
  async refresh() {
    try { await this.load(); } catch (e) { if (!(e instanceof ApiError)) throw e; }
  }

  async signIn(userName: string, password: string) {
    // A fresh antiforgery token first, in case the page was open for days.
    await this.api.get('auth/session');
    await this.enter(await this.api.post<User>('auth/login', { userName, password }));
  }

  async changePassword(currentPassword: string, newPassword: string) {
    await this.enter(await this.api.post<User>('auth/change-password', { currentPassword, newPassword }));
  }

  async changeEmail(newEmail: string, currentPassword: string) {
    this.set(await this.api.put<User>('auth/email', { newEmail, currentPassword }));
  }

  async signOut() {
    await this.api.post('auth/logout');
    this.set(null);
    await this.router.navigate(['/login']);
  }

  async setLanguage(lang: Lang) {
    await this.i18n.use(lang);
    if (!this.user() || this.user()!.language === lang) return;
    await this.api.put('auth/language', { language: lang });
    this.set({ ...this.user()!, language: lang });
  }

  async loadSettings() {
    const settings = await this.api.get<Settings>('settings');
    this.i18n.settings.set(settings);
    localStorage.setItem(SETTINGS, JSON.stringify(settings));
  }

  /** All windows share one sign-in, so they follow the one where it changed. */
  private async follow(key: string | null) {
    if (key === SETTINGS) { const settings = read<Settings>(SETTINGS); if (settings) this.i18n.settings.set(settings); }
    if (key !== KEY && key !== null) return;
    const before = this.user(), user = read<User>(KEY), page = this.router.url.split(/[?#]/)[0];
    this.user.set(user);
    if (user && user.language !== this.i18n.lang()) await this.i18n.use(user.language);
    // Pages opened from an email work with or without a sign-in, so they stay.
    if (EMAIL_PAGES.includes(page)) return;
    if (!user) { if (before) await this.router.navigateByUrl('/login'); }
    else if (user.id !== before?.id || page === '/password') await this.router.navigateByUrl('/', { replaceUrl: page === '/login' || page === '/password' });
  }

  private async load() {
    const { user, canEmail } = await this.api.get<{ user: User | null; canEmail: boolean }>('auth/session');
    this.canEmail.set(canEmail);
    await this.enter(user);
  }

  private async enter(user: User | null) {
    // Another person's order or menu must never carry over.
    if (read<User>(KEY)?.id !== user?.id) clearDevice();
    this.set(user);
    if (!user) return;
    if (user.language !== this.i18n.lang()) await this.i18n.use(user.language);
    if (!user.mustChangePassword) await this.loadSettings();
  }

  private set(user: User | null) {
    this.user.set(user);
    if (user) localStorage.setItem(KEY, JSON.stringify(user));
    else clearDevice();
  }
}

export function read<T>(key: string): T | null {
  try { return JSON.parse(localStorage.getItem(key) ?? 'null') as T | null; } catch { return null; }
}

function clearDevice() {
  [KEY, SETTINGS, ...Object.values(DEVICE)].forEach((k) => localStorage.removeItem(k));
  if (!('caches' in globalThis)) return;
  // Menu photos kept by the service worker. The entries go, the cache itself stays usable.
  void caches.keys().then((names) => Promise.all(names.filter((n) => n.includes(':data:') && n.endsWith(':cache')).map(async (n) => {
    const cache = await caches.open(n);
    await Promise.all((await cache.keys()).map((r) => cache.delete(r)));
  })));
}

/** Signed in, with a password of their own, and with the route's permission if it names one. */
export const signedIn: CanActivateFn = (route) => {
  const session = inject(Session), router = inject(Router), user = session.user();
  if (!user) return router.parseUrl('/login');
  if (user.mustChangePassword) return router.parseUrl('/password');
  const permission = route.data['permission'] as string | undefined;
  return !permission || session.can(permission) || router.parseUrl('/');
};
