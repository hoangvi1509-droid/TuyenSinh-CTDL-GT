/* Presentation only: sidebar behaviour. No fetch, no input changes, no storage.
   - keeps the active item visible when the sidebar scrolls;
   - small screens: Esc closes the drawer, focus moves into it on open and back to the menu button on close. */
(() => {
  const NAV = '.sidebar__nav', SHELL = '.app-shell', TOGGLE = '.sidebar-toggle';
  const reduce = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

  const revealActive = () => {
    const nav = document.querySelector(NAV);
    const active = nav?.querySelector('[aria-current="page"]');
    if (!active || nav.scrollHeight <= nav.clientHeight) return;
    const a = active.getBoundingClientRect(), n = nav.getBoundingClientRect();
    if (a.top >= n.top && a.bottom <= n.bottom) return;
    nav.scrollTo({top: nav.scrollTop + a.top - n.top - 48, behavior: reduce() ? 'instant' : 'smooth'});
  };

  // Drawer focus: react to the nav-open class that Blazor sets on .app-shell.
  let wasOpen = false;
  const syncDrawer = () => {
    const shell = document.querySelector(SHELL);
    const open = !!shell?.classList.contains('nav-open');
    if (open === wasOpen) return;
    wasOpen = open;
    if (open) {
      // Wait for visibility to switch on before focusing.
      requestAnimationFrame(() => (shell.querySelector(NAV + ' [aria-current="page"]') || shell.querySelector(NAV + ' a'))?.focus());
    } else if (shell?.contains(document.activeElement) && document.activeElement.closest('.sidebar')) {
      document.querySelector(TOGGLE)?.focus();
    }
  };

  document.addEventListener('keydown', (e) => {
    if (e.key !== 'Escape') return;
    const shell = document.querySelector(SHELL);
    if (!shell?.classList.contains('nav-open')) return;
    e.preventDefault();
    document.querySelector(TOGGLE)?.click();
    document.querySelector(TOGGLE)?.focus();
  });

  let frame = 0;
  const schedule = () => { cancelAnimationFrame(frame); frame = requestAnimationFrame(() => { revealActive(); syncDrawer(); }); };
  // Watch only the attributes that matter (aria-current on nav items, class on the shell).
  new MutationObserver(schedule).observe(document.body, {childList:true, subtree:true, attributes:true, attributeFilter:['aria-current','class']});
  schedule();
})();
