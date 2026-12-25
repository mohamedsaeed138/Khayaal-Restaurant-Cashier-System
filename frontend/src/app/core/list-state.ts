import { DestroyRef, computed, inject, signal } from '@angular/core';
import { Api, ApiError, Params, toApiError } from './api';
import { Paged } from './models';

export interface ListRef {
  readonly loading: () => boolean;
  readonly error: () => ApiError | null;
  readonly items: () => readonly unknown[];
  readonly total: () => number;
  readonly query: () => Params;
  readonly filtered: () => boolean;
  /** Goes up each time the filters are cleared, for controls that keep a choice of their own. */
  readonly cleared: () => number;
  set(changes: Params): void;
  sort(column: string): void;
  clear(): void;
  reload(): Promise<void>;
}

/**
 * One server-side list: its filters, sort and page, and the rows they give.
 * Lists with totals answer { page, totals }; `extra` holds everything beside the page.
 */
export class ListState<T, X = unknown> implements ListRef {
  private readonly api = inject(Api);
  private run = 0;
  private readonly answer = signal<Paged<T> | null>(null);
  readonly extra = signal<X | null>(null);
  readonly query = signal<Params>({});
  readonly cleared = signal(0);
  readonly loading = signal(true);
  readonly error = signal<ApiError | null>(null);
  readonly items = computed<readonly T[]>(() => this.answer()?.items ?? []);
  readonly total = computed(() => this.answer()?.totalCount ?? 0);
  readonly filtered = computed(() => Object.entries(this.query()).some(([k, v]) => !SHAPE.has(k) && this.start[k] !== v && v !== undefined && v !== ''));

  constructor(readonly path: string, private readonly start: Params = {}, initial: Params = {}) {
    this.query.set({ page: 1, pageSize: 25, ...start, ...initial });
    inject(DestroyRef).onDestroy(() => this.run++);
    void this.reload();
  }

  /** Any change other than the page itself goes back to page 1. */
  set(changes: Params) {
    this.query.update((q) => ({ ...q, page: 1, ...changes }));
    void this.reload();
  }

  sort(column: string) {
    const q = this.query();
    this.set({ sortBy: column, sortDir: q['sortBy'] === column && q['sortDir'] !== 'desc' ? 'desc' : 'asc' });
  }

  clear() {
    this.cleared.update((n) => n + 1);
    const { pageSize, sortBy, sortDir } = this.query();
    this.query.set({ page: 1, ...this.start, pageSize, sortBy, sortDir });
    void this.reload();
  }

  async reload() {
    const run = ++this.run;
    this.loading.set(true);
    try {
      const body = await this.api.get<Paged<T> | ({ page: Paged<T> } & X)>(this.path, this.query());
      // Only the latest request may fill the table; a slow older one is ignored.
      if (run !== this.run) return;
      const page = 'items' in (body as object) ? (body as Paged<T>) : (body as { page: Paged<T> }).page;
      if (!page.items.length && page.totalCount && page.page > 1) return this.set({ page: Math.ceil(page.totalCount / page.pageSize) });
      this.answer.set(page);
      this.extra.set(body as X);
      this.error.set(null);
    } catch (e) {
      if (run === this.run) this.error.set(toApiError(e));
    } finally {
      if (run === this.run) this.loading.set(false);
    }
  }
}

const SHAPE = new Set(['page', 'pageSize', 'sortBy', 'sortDir']);
