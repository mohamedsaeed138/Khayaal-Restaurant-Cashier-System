/** Long enough to read the logo. A slower start is not made any longer. */
const SHOWN = 1200, FADE = 300;

/**
 * Takes the opening screen of index.html away once the app has started, or failed to. `public/theme.js` decides when it
 * appears: only in the installed app, once each time it is opened.
 */
export function leaveSplash() {
  const page = document.documentElement;
  if (!page.dataset['splash']) return;
  setTimeout(() => {
    page.dataset['splash'] = 'leaving';
    setTimeout(() => delete page.dataset['splash'], FADE);
  }, Math.max(0, SHOWN - performance.now()));
}
