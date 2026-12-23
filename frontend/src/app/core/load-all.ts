import { Api, Params } from './api';
import { Paged } from './models';

/** Every page of a short list, such as the menu or the choices of a dropdown. */
export async function loadAll<T>(api: Api, path: string, params: Params = {}): Promise<T[]> {
  const all: T[] = [];
  for (let page = 1; ; page++) {
    const result = await api.get<Paged<T>>(path, { ...params, page, pageSize: 100 });
    all.push(...result.items);
    if (!result.items.length || all.length >= result.totalCount) return all;
  }
}
