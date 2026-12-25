import { BreakpointObserver } from '@angular/cdk/layout';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { PageNav } from './page-nav';

describe('PageNav', () => {
  let navigation: EventTarget & { canGoBack: boolean; canGoForward: boolean };
  beforeEach(() => { navigation = Object.assign(new EventTarget(), { canGoBack: false, canGoForward: false }); vi.stubGlobal('navigation', navigation); });
  afterEach(() => vi.unstubAllGlobals());
  async function make(installed: boolean) {
    TestBed.configureTestingModule({ providers: [{ provide: BreakpointObserver, useValue: { observe: () => of({ matches: installed }) } }] });
    const nav = TestBed.createComponent(PageNav);
    await nav.whenStable();
    return { nav, off: () => [...(nav.nativeElement as HTMLElement).querySelectorAll('button')].map((b) => b.disabled) };
  }

  it('shows nothing in a browser tab, which has its own buttons', async () => expect((await make(false)).off()).toEqual([]));

  it('turns back and forward on only when they lead somewhere', async () => {
    const { nav, off } = await make(true);
    expect(off()).toEqual([true, true, false]);
    navigation.canGoBack = true;
    navigation.dispatchEvent(new Event('currententrychange'));
    await nav.whenStable();
    expect(off()).toEqual([false, true, false]);
  });
});
