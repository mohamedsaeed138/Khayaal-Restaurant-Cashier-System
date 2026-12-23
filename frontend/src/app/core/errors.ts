import { ErrorHandler, Injectable, inject } from '@angular/core';
import { Api, ApiError } from './api';
import { Session } from './session';
import { Toasts } from '../ui/toasts';
import { VERSION } from './version';

/** Unexpected browser errors go to the server log. Expected API failures only show their message. */
@Injectable()
export class AppErrorHandler implements ErrorHandler {
  private readonly api = inject(Api);
  private readonly session = inject(Session);
  private readonly toasts = inject(Toasts);
  private sent = 0;

  handleError(error: unknown) {
    const cause = (error as { rejection?: unknown })?.rejection ?? error;
    if (cause instanceof ApiError) {
      if (cause.status !== 401) this.toasts.error(cause);
      return;
    }
    console.error(cause);
    this.toasts.show('error.unknown', 'bad');
    if (!this.session.user() || this.sent++ >= 10) return;
    const e = cause as Error;
    this.api.post('logs/client', { message: String(e?.message ?? cause), stack: e?.stack, page: location.pathname, version: VERSION }).catch(() => {});
  }
}
