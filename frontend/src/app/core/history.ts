import { inject } from '@angular/core';
import { Router } from '@angular/router';
import type { Action } from '../ui/list';
import { Session } from './session';

/** The "History" row action, for people who may read the audit log. */
export function historyAction() {
  const router = inject(Router), session = inject(Session);
  return (entityType: string, entityId: number): Action => ({
    icon: 'history', label: 'history', show: session.can('Audit.View'),
    run: () => router.navigate(['/audit'], { queryParams: { entityType, entityId } }),
  });
}
