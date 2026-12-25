import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { followLaunches } from './launch';

describe('followLaunches', () => {
  let open: (launch: { targetURL?: string }) => void, time = 0;
  const navigateByUrl = vi.fn(), at = (path: string) => ({ targetURL: location.origin + path });
  beforeEach(() => {
    navigateByUrl.mockClear();
    time = 0;
    vi.spyOn(performance, 'now').mockImplementation(() => time);
    vi.stubGlobal('launchQueue', { setConsumer: (c: typeof open) => (open = c) });
    TestBed.configureTestingModule({ providers: [{ provide: Router, useValue: { navigateByUrl } }] });
    TestBed.runInInjectionContext(followLaunches);
  });
  afterEach(() => { vi.unstubAllGlobals(); vi.restoreAllMocks(); });

  it('opens a link from an email in the window already open, with its secret part', () => {
    time = 5000;
    open(at('/reset-password#user=1&token=a%2Bb'));
    expect(navigateByUrl.mock.calls).toEqual([['/reset-password#user=1&token=a%2Bb']]);
  });

  it('stays on the page when the app icon is pressed again, or the address is not ours', () => {
    time = 5000;
    open(at('/')); open({}); open({ targetURL: 'https://example.com/bills' });
    expect(navigateByUrl).not.toHaveBeenCalled();
  });

  it('ignores the launch that opened this window', () => {
    open(at('/bills'));
    expect(navigateByUrl).not.toHaveBeenCalled();
  });
});
