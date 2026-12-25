import { leaveSplash } from './splash';

describe('leaveSplash', () => {
  const page = document.documentElement;
  beforeEach(() => { vi.useFakeTimers(); });
  afterEach(() => { vi.useRealTimers(); vi.restoreAllMocks(); delete page.dataset['splash']; });
  const started = (after: number) => { page.dataset['splash'] = 'on'; vi.spyOn(performance, 'now').mockReturnValue(after); leaveSplash(); };

  it('stays long enough to be read when the app starts quickly', () => {
    started(200);
    vi.advanceTimersByTime(999);
    expect(page.dataset['splash']).toBe('on');
    vi.advanceTimersByTime(1);
    expect(page.dataset['splash']).toBe('leaving');
    vi.advanceTimersByTime(300);
    expect(page.dataset['splash']).toBeUndefined();
  });

  it('adds no wait to a slow start', () => {
    started(5000);
    vi.advanceTimersByTime(0);
    expect(page.dataset['splash']).toBe('leaving');
  });
});
