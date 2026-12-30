/* Light/dark theme. Follows the device setting (prefers-color-scheme), live.
   The toggle button is a manual override, kept in localStorage ("ts-theme-override") only while it
   differs from the device; when the device switches mode, the override is dropped and the page follows again.
   Presentation only: never touches records, forms or API calls. */
(() => {
  const KEY = 'ts-theme-override';
  const device = matchMedia('(prefers-color-scheme: dark)');
  const root = document.documentElement;
  const COLORS = { light: '#0a2f86', dark: '#081a47' };

  const deviceTheme = () => device.matches ? 'dark' : 'light';
  let override = null;
  const setOverride = (theme) => {
    override = !theme || theme === deviceTheme() ? null : theme;
    try { if (override) localStorage.setItem(KEY, override); else localStorage.removeItem(KEY); } catch { /* private mode: lasts this page only */ }
  };
  const wanted = () => override || deviceTheme();
  const current = () => root.getAttribute('data-theme') === 'dark' ? 'dark' : 'light';

  const sync = () => {
    const dark = current() === 'dark';
    document.querySelectorAll('.theme-toggle').forEach(b => {
      // The label names the action ("switch to …"), so the button is not a pressed/unpressed toggle:
      // combining aria-pressed with a changing label would announce the wrong state.
      const title = dark ? 'Chuyển sang giao diện sáng' : 'Chuyển sang giao diện tối';
      if (b.hasAttribute('aria-pressed')) b.removeAttribute('aria-pressed');
      if (b.title !== title) b.title = title;
      if (b.getAttribute('aria-label') !== title) b.setAttribute('aria-label', title);
      const label = b.querySelector('.theme-label'), text = dark ? 'Giao diện sáng' : 'Giao diện tối';
      // Only write when different, so the DOM observer below cannot loop.
      if (label && label.textContent !== text) label.textContent = text;
    });
    const meta = document.querySelector('meta[name="theme-color"]');
    if (meta && meta.getAttribute('content') !== COLORS[current()]) meta.setAttribute('content', COLORS[current()]);
  };

  const apply = (theme) => {
    if (root.getAttribute('data-theme') !== theme) root.setAttribute('data-theme', theme);
    sync();
  };

  // Event delegation: keeps working after Blazor re-renders or patches the page.
  document.addEventListener('click', (e) => {
    const btn = e.target.closest && e.target.closest('.theme-toggle');
    if (!btn) return;
    const next = current() === 'dark' ? 'light' : 'dark';
    setOverride(next);
    apply(next);
  });

  // The device switched between light and dark: follow it, dropping any manual choice.
  device.addEventListener('change', () => { setOverride(null); apply(deviceTheme()); });

  // Blazor enhanced navigation may rewrite <html> attributes; restore the wanted theme.
  new MutationObserver(() => {
    const want = wanted();
    if (root.getAttribute('data-theme') !== want) apply(want); else sync();
  }).observe(root, { attributes: true, attributeFilter: ['data-theme'] });

  // The toggle button is a direct child of <body>; re-sync only if <body>'s children are replaced,
  // not on every Blazor render deeper in the page.
  new MutationObserver(sync).observe(document.body, { childList: true, subtree: true });

  try {
    localStorage.removeItem('ts-theme'); // key of the old, permanent choice
    const kept = localStorage.getItem(KEY);
    if (kept === 'dark' || kept === 'light') setOverride(kept);
  } catch { /* storage blocked: device setting only */ }
  apply(wanted());
})();
