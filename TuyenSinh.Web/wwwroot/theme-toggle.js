/* Light/dark theme toggle. Presentation only: stores the choice in localStorage
   ("ts-theme"), never touches records, forms or API calls. */
(() => {
  const KEY = 'ts-theme';
  const root = document.documentElement;
  const COLORS = { light: '#0b1222', dark: '#080d18' };

  const saved = () => { try { return localStorage.getItem(KEY); } catch { return null; } };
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
    try { localStorage.setItem(KEY, next); } catch { /* private mode: theme lasts this page only */ }
    apply(next);
  });

  // Blazor enhanced navigation may rewrite <html> attributes; restore the saved choice.
  new MutationObserver(() => {
    const want = saved() === 'dark' ? 'dark' : 'light';
    if (root.getAttribute('data-theme') !== want) apply(want); else sync();
  }).observe(root, { attributes: true, attributeFilter: ['data-theme'] });

  // The toggle button is a direct child of <body>; re-sync only if <body>'s children are replaced,
  // not on every Blazor render deeper in the page.
  new MutationObserver(sync).observe(document.body, { childList: true, subtree: true });

  apply(saved() === 'dark' ? 'dark' : 'light');
})();
