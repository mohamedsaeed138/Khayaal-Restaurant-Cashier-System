import { inject } from '@angular/core';
import { Router } from '@angular/router';

interface LaunchQueue { setConsumer(consumer: (launch: { targetURL?: string }) => void): void }

/**
 * Opening the installed app again returns to the window already open (`launch_handler` in the manifest), on the page it was on.
 * The browser then leaves links to us: one from an email must still open here.
 */
export function followLaunches() {
  const queue = (globalThis as { launchQueue?: LaunchQueue }).launchQueue, router = inject(Router), started = performance.now();
  queue?.setConsumer(({ targetURL }) => {
    // The launch that opened this window, which has loaded its page by itself.
    if (!targetURL || performance.now() - started < 1000) return;
    const url = new URL(targetURL);
    if (url.origin === location.origin && url.pathname !== '/') void router.navigateByUrl(url.pathname + url.search + url.hash);
  });
}
