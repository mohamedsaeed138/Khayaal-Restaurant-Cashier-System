// Runs before the page draws, so it never flashes the wrong theme. A file of its own because the security policy blocks inline scripts.
(() => {
  const system = matchMedia('(prefers-color-scheme: light)');
  const apply = () => {
    let choice = null;
    try { choice = localStorage.getItem('khayaal.theme'); } catch { /* storage is blocked: keep the default */ }
    const theme = choice === 'light' || (choice === 'system' && system.matches) ? 'light' : 'dark';
    document.documentElement.dataset.theme = theme;
    document.querySelector('meta[name=theme-color]')?.setAttribute('content', theme === 'light' ? '#f6f3f0' : '#17181f');
  };
  apply();
  system.addEventListener('change', apply);
  addEventListener('storage', apply);
  addEventListener('khayaal:theme', apply);
  // The opening screen in index.html: only in the installed app, and not again when it is refreshed.
  try {
    if (matchMedia('(display-mode: standalone)').matches && !sessionStorage.getItem('khayaal.opened')) document.documentElement.dataset.splash = 'on';
    sessionStorage.setItem('khayaal.opened', '1');
  } catch { /* storage is blocked: open without it */ }
})();
