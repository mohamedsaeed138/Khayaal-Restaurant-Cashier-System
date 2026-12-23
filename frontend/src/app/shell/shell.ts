import { CdkMenu, CdkMenuItem, CdkMenuTrigger } from '@angular/cdk/menu';
import { Component, computed, effect, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { Api } from '../core/api';
import { I18n } from '../core/i18n';
import { Pwa } from '../core/pwa';
import { Session } from '../core/session';
import { Icon, IconName } from '../ui/icon';

const NAV: { path: string; icon: IconName; permission: string }[] = [
  { path: '/', icon: 'home', permission: 'Bills.Create' }, { path: '/booking', icon: 'booking', permission: 'Bookings.Manage' },
  { path: '/raw', icon: 'raw', permission: 'Materials.View' }, { path: '/relations', icon: 'relations', permission: 'Recipes.View' },
  { path: '/bills', icon: 'bills', permission: 'Bills.ViewOwn' }, { path: '/purchases', icon: 'purchases', permission: 'Purchases.Manage' },
  { path: '/best-sales', icon: 'best', permission: 'Reports.View' }, { path: '/credits', icon: 'credits', permission: 'Account.Own' },
];
const OWNER: typeof NAV = [
  { path: '/users', icon: 'users', permission: 'Users.Manage' }, { path: '/audit', icon: 'audit', permission: 'Audit.View' },
  { path: '/logs', icon: 'logs', permission: 'Logs.View' }, { path: '/settings', icon: 'settings', permission: 'Settings.Manage' },
];

@Component({
  selector: 'app-shell',
  imports: [CdkMenu, CdkMenuItem, CdkMenuTrigger, Icon, RouterLink, RouterLinkActive, RouterOutlet],
  template: `
    <div class="shell">
      <nav class="sidebar" [attr.aria-label]="t('nav')">
        <div class="logo"><img src="brand/logo.webp" alt="Khayaal" width="64" height="64" /></div>
        @for (item of nav(); track item.path) {
          @if (item.path === '/users') { <hr /> }
          <a [routerLink]="item.path" routerLinkActive="active" ariaCurrentWhenActive="page" [routerLinkActiveOptions]="{ exact: item.path === '/' }"><app-icon [name]="item.icon" />{{ t('nav.' + item.icon) }}</a>
        }
      </nav>
      <div class="main">
        @if (offline()) { <div class="banner" role="status"><app-icon name="offline" /> {{ t('offline.banner') }}</div> }
        @if (pwa.updateReady()) { <div class="banner" role="status">{{ t('update.ready') }} <button type="button" class="btn" (click)="pwa.update()">{{ t('update.now') }}</button></div> }
        <header class="topbar">
          <h1>{{ title() }}</h1>
          @if (pwa.installable()) { <button type="button" class="btn ghost" (click)="pwa.install()"><app-icon name="download" /> {{ t('install') }}</button> }
          <button type="button" class="btn ghost" [attr.lang]="other()" (click)="session.setLanguage(other())"><app-icon name="lang" /> {{ other() === 'ar' ? 'العربية' : 'English' }}</button>
          @if (session.user(); as user) {
            <button type="button" class="who" [cdkMenuTriggerFor]="account"><app-icon name="user" /><span><bdi>{{ user.fullName }}</bdi><small>{{ t('role.' + user.role) }}</small></span></button>
          }
          <ng-template #account><div class="menu" cdkMenu>
            <button type="button" cdkMenuItem (cdkMenuItemTriggered)="router.navigateByUrl('/password')"><app-icon name="key" /> {{ t('password.change') }}</button>
            <button type="button" cdkMenuItem (cdkMenuItemTriggered)="session.signOut()"><app-icon name="out" /> {{ t('signout') }}</button>
          </div></ng-template>
        </header>
        <router-outlet />
      </div>
    </div>`,
  styles: `:host { display: block; } router-outlet { display: none; }`,
})
export class Shell {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  readonly router = inject(Router);
  readonly session = inject(Session);
  readonly pwa = inject(Pwa);
  readonly i18n = inject(I18n);
  readonly t = this.i18n.t;
  readonly nav = computed(() => [...NAV, ...OWNER].filter((n) => this.session.can(n.permission)));
  readonly other = computed(() => (this.i18n.lang() === 'ar' ? 'en' : 'ar'));
  readonly offline = computed(() => !this.pwa.online() || !this.api.reachable());
  private readonly key = toSignal(this.router.events.pipe(filter((e) => e instanceof NavigationEnd), map(() => this.childTitle())), { initialValue: this.childTitle() });
  readonly title = computed(() => this.t(this.key() || 'nav.home'));

  constructor() {
    const tab = inject(Title);
    effect(() => tab.setTitle(`${this.title()} · Khayaal`));
  }
  private childTitle(): string { return this.route.snapshot.firstChild?.data['title'] ?? ''; }
}
