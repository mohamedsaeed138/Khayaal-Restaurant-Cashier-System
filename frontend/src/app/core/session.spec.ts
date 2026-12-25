import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { FakeApi, SETTINGS, settle } from '../../testing';
import { Api, ApiError } from './api';
import { DEVICE, Session } from './session';

const user = { id: 1, userName: 'a', fullName: 'A', role: 'Cashier', language: 'en', mustChangePassword: false, permissions: ['Bills.Create'], email: null, pendingEmail: null };

describe('Session', () => {
  let api: FakeApi, session: Session;
  beforeEach(() => {
    localStorage.clear();
    vi.stubGlobal('fetch', async () => ({ ok: true, json: async () => ({}) }));
    TestBed.configureTestingModule({ providers: [provideRouter([{ path: 'login', children: [] }, { path: 'reset-password', children: [] }, { path: '', children: [] }]), { provide: Api, useClass: FakeApi }] });
    api = TestBed.inject(Api) as unknown as FakeApi;
    session = TestBed.inject(Session);
  });
  afterEach(() => vi.unstubAllGlobals());

  async function start(answer: unknown) {
    const started = session.start();
    await settle();
    if (answer instanceof ApiError) api.calls[0].fail(answer); else api.calls[0].answer({ user: answer, canEmail: true });
    await settle();
    api.calls[1]?.answer(SETTINGS);
    await started;
  }

  it('allows only what the server listed', async () => {
    await start(user);
    expect([session.can('Bills.Create'), session.can('Users.Manage')]).toEqual([true, false]);
  });

  it('opens without a connection as the person already signed in', async () => {
    localStorage.setItem('khayaal.session', JSON.stringify(user));
    await start(new ApiError(0, 'offline'));
    expect(session.user()?.fullName).toBe('A');
    // Unknown is not "no": the sign-in page must not say that email is off.
    expect(session.canEmail()).toBeUndefined();
  });

  it('keeps the theme when the person signs out, because it belongs to the device', async () => {
    localStorage.setItem('khayaal.theme', 'light');
    await start(user);
    api.onSignedOut();
    expect(localStorage.getItem('khayaal.theme')).toBe('light');
  });

  async function otherWindow(saved: unknown) {
    if (saved) localStorage.setItem('khayaal.session', JSON.stringify(saved)); else localStorage.removeItem('khayaal.session');
    dispatchEvent(new StorageEvent('storage', { key: 'khayaal.session' }));
    await settle();
  }

  it('follows a sign-out and a new sign-in from another window', async () => {
    const router = TestBed.inject(Router);
    await start(user);
    await otherWindow(null);
    expect([session.user(), router.url]).toEqual([null, '/login']);
    await otherWindow({ ...user, id: 2 });
    expect([session.user()?.id, router.url]).toEqual([2, '/']);
  });

  it('keeps an email link open when another window signs out', async () => {
    const router = TestBed.inject(Router);
    await start(user);
    await router.navigateByUrl('/reset-password');
    await otherWindow(null);
    expect([session.user(), router.url]).toEqual([null, '/reset-password']);
  });

  it('stays signed in when asking again fails', async () => {
    await start(user);
    const asked = session.refresh();
    await settle();
    api.calls.at(-1)!.fail(new ApiError(0, 'offline'));
    await asked;
    expect([session.user()?.id, session.canEmail()]).toEqual([1, true]);
  });

  it('still starts when the server answers with an error', async () => {
    await start(new ApiError(500, 'http.500'));
    expect(session.user()).toBeNull();
  });

  it('wipes the order and menu when another person signs in, or the session ends', async () => {
    localStorage.setItem('khayaal.session', JSON.stringify({ ...user, id: 2 }));
    localStorage.setItem(DEVICE.order, '{}');
    await start(user);
    expect(localStorage.getItem(DEVICE.order)).toBeNull();
    localStorage.setItem(DEVICE.menu, '[]');
    api.onSignedOut();
    expect([session.user(), localStorage.getItem(DEVICE.menu), localStorage.getItem('khayaal.session')]).toEqual([null, null, null]);
  });
});
