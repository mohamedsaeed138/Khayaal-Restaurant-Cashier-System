import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { catchError, firstValueFrom, Observable, timeout } from 'rxjs';

export type Params = Record<string, string | number | boolean | null | undefined>;

/** What every failed request becomes: a stable code to translate, plus details. */
export class ApiError extends Error {
  constructor(readonly status: number, readonly code: string, readonly data: unknown = null, readonly errorId?: string,
    readonly fields: Record<string, string[]> = {}) { super(code); }
}

export function toApiError(e: unknown): ApiError {
  if (e instanceof ApiError) return e;
  if (!(e instanceof HttpErrorResponse)) return new ApiError(0, 'offline');
  if (e.status === 0 || e.status === 504 || e.status === 502) return new ApiError(0, 'offline');
  let body = e.error;
  if (typeof body === 'string') { try { body = JSON.parse(body); } catch { body = null; } }
  return new ApiError(e.status, body?.code ?? `http.${e.status}`, body?.data, body?.errorId, body?.errors);
}

@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);
  /** False after a request could not reach the server, true again after one did. */
  readonly reachable = signal(true);
  /** Set by the session: called when the server no longer accepts who we are. */
  onSignedOut = () => {};

  get<T>(path: string, params: Params = {}) { return this.run(this.http.get<T>(url(path), { params: clean(params) })); }
  post<T = void>(path: string, body: unknown = {}) { return this.run(this.http.post<T>(url(path), body)); }
  put<T = void>(path: string, body: unknown) { return this.run(this.http.put<T>(url(path), body)); }
  delete<T = void>(path: string) { return this.run(this.http.delete<T>(url(path))); }

  async download(path: string, params: Params) {
    const file = this.http.get(url(path), { params: clean(params), responseType: 'blob', observe: 'response' }).pipe(
      // An error to a file request arrives as a file too; unpack it to show its message.
      catchError(async (e: HttpErrorResponse) => { throw new HttpErrorResponse({ status: e.status, error: e.error instanceof Blob ? await e.error.text() : e.error }); }));
    const response = await this.run(file);
    const name = /filename="?([^";]+)/.exec(response.headers.get('Content-Disposition') ?? '')?.[1] ?? 'export.xlsx';
    const link = Object.assign(document.createElement('a'), { href: URL.createObjectURL(response.body!), download: name });
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 10_000);
  }

  private async run<T>(request: Observable<T>): Promise<T> {
    try {
      const result = await firstValueFrom(request.pipe(timeout(30_000)));
      this.reachable.set(true);
      return result;
    } catch (e) {
      const error = toApiError(e);
      this.reachable.set(error.code !== 'offline');
      if (error.status === 401) this.onSignedOut();
      throw error;
    }
  }
}

const url = (path: string) => '/api/' + path;
function clean(params: Params) {
  return Object.fromEntries(Object.entries(params).filter(([, v]) => v !== null && v !== undefined && v !== '')) as Record<string, string | number | boolean>;
}
