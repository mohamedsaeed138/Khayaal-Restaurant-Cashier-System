import { Injectable, inject, signal } from '@angular/core';
import { SwUpdate } from '@angular/service-worker';

interface InstallEvent extends Event { prompt(): Promise<unknown> }

/** Installing, and updating only when the person agrees, never in the middle of an order. */
@Injectable({ providedIn: 'root' })
export class Pwa {
  private readonly updates = inject(SwUpdate);
  private event: InstallEvent | null = null;
  readonly online = signal(navigator.onLine);
  readonly updateReady = signal(false);
  readonly installable = signal(false);

  constructor() {
    addEventListener('online', () => this.online.set(true));
    addEventListener('offline', () => this.online.set(false));
    addEventListener('beforeinstallprompt', (e) => { e.preventDefault(); this.event = e as InstallEvent; this.installable.set(true); });
    addEventListener('appinstalled', () => this.installable.set(false));
    if (!this.updates.isEnabled) return;
    this.updates.versionUpdates.subscribe((e) => { if (e.type === 'VERSION_READY') this.updateReady.set(true); });
    this.updates.unrecoverable.subscribe(() => this.updateReady.set(true));
    // Tills stay open for days, so ask every half hour.
    setInterval(() => void this.updates.checkForUpdate().catch(() => {}), 30 * 60_000);
  }

  async install() { await this.event?.prompt(); this.event = null; this.installable.set(false); }
  update() { location.reload(); }
}
