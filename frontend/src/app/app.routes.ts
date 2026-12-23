import { Routes } from '@angular/router';
import { signedIn } from './core/session';

/** `title` is a translation key; the shell shows it and sets the browser tab. */
const page = (path: string, name: string, permission: string, load: NonNullable<Routes[0]['loadComponent']>) =>
  ({ path, canActivate: [signedIn], data: { title: `nav.${name}`, permission }, loadComponent: load });

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./features/login').then((m) => m.LoginPage) },
  { path: 'password', loadComponent: () => import('./features/login').then((m) => m.PasswordPage) },
  { path: 'forgot-password', loadComponent: () => import('./features/email-links').then((m) => m.ForgotPage) },
  { path: 'reset-password', loadComponent: () => import('./features/email-links').then((m) => m.ResetPage) },
  { path: 'confirm-email', loadComponent: () => import('./features/email-links').then((m) => m.ConfirmEmailPage) },
  {
    path: '', canActivate: [signedIn], loadComponent: () => import('./shell/shell').then((m) => m.Shell),
    children: [
      page('', 'home', 'Bills.Create', () => import('./features/home/home').then((m) => m.HomePage)),
      page('booking', 'booking', 'Bookings.Manage', () => import('./features/booking').then((m) => m.BookingPage)),
      page('raw', 'raw', 'Materials.View', () => import('./features/raw').then((m) => m.RawPage)),
      page('relations', 'relations', 'Recipes.View', () => import('./features/relations').then((m) => m.RelationsPage)),
      page('bills', 'bills', 'Bills.ViewOwn', () => import('./features/bills').then((m) => m.BillsPage)),
      page('purchases', 'purchases', 'Purchases.Manage', () => import('./features/purchases').then((m) => m.PurchasesPage)),
      page('best-sales', 'best', 'Reports.View', () => import('./features/best-sales').then((m) => m.BestSalesPage)),
      page('credits', 'credits', 'Account.Own', () => import('./features/credits').then((m) => m.CreditsPage)),
      page('account', 'account', 'Account.Own', () => import('./features/account').then((m) => m.AccountPage)),
      page('users', 'users', 'Users.Manage', () => import('./features/users').then((m) => m.UsersPage)),
      page('audit', 'audit', 'Audit.View', () => import('./features/audit').then((m) => m.AuditPage)),
      page('logs', 'logs', 'Logs.View', () => import('./features/logs').then((m) => m.LogsPage)),
      page('settings', 'settings', 'Settings.Manage', () => import('./features/settings').then((m) => m.SettingsPage)),
    ],
  },
  { path: '**', redirectTo: '' },
];
