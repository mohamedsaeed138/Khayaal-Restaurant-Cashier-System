import { TestBed } from '@angular/core/testing';
import { FakeApi, settle } from '../../testing';
import { Api, ApiError } from './api';
import { ListState } from './list-state';

const page = (items: unknown[], totalCount = items.length, number = 1) => ({ items, totalCount, page: number, pageSize: 25 });

describe('ListState', () => {
  let api: FakeApi, list: ListState<string>;
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [{ provide: Api, useClass: FakeApi }] });
    api = TestBed.inject(Api) as unknown as FakeApi;
    list = TestBed.runInInjectionContext(() => new ListState<string>('things', { sortBy: 'name' }));
  });

  it('ignores an older answer that arrives late', async () => {
    list.set({ search: 'b' });
    api.calls[1].answer(page(['new']));
    await settle();
    api.calls[0].answer(page(['old']));
    await settle();
    expect(list.items()).toEqual(['new']);
    expect(list.loading()).toBe(false);
  });

  it('goes back to page 1 when a filter changes, and turns the sort around', () => {
    list.set({ page: 4 });
    list.set({ search: 'x' });
    expect(list.query()['page']).toBe(1);
    // It already starts sorted by name, so the first click turns it around.
    const directions = ['name', 'name', 'price'].map((c) => { list.sort(c); return list.query()['sortDir']; });
    expect(directions).toEqual(['desc', 'asc', 'asc']);
  });

  it('steps back when the last page became empty', async () => {
    list.set({ page: 3 });
    api.calls[1].answer(page([], 50, 3));
    await settle();
    expect(api.calls[2].params['page']).toBe(2);
  });

  it('keeps the error and recovers on retry', async () => {
    api.calls[0].fail(new ApiError(0, 'offline'));
    await settle();
    expect(list.error()?.code).toBe('offline');
    const retry = list.reload();
    api.calls[1].answer(page(['a']));
    await retry;
    expect([list.error(), list.items()]).toEqual([null, ['a']]);
  });

  it('knows when filters are on, and clears them', () => {
    expect(list.filtered()).toBe(false);
    list.set({ category: 'Hot' });
    expect(list.filtered()).toBe(true);
    list.clear();
    expect([list.filtered(), list.query()['sortBy']]).toEqual([false, 'name']);
  });
});
