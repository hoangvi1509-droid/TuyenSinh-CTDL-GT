/* Presentation only: keep the active navigation item visible after a Blazor render.
   No fetch, no input changes, no storage, no interception of events. */
(() => {
  const revealActive = () => {
    const nav = document.querySelector('.nav');
    const active = nav?.querySelector('button[aria-current="page"]');
    if (!active || nav.scrollWidth <= nav.clientWidth) return;
    const a = active.getBoundingClientRect(), n = nav.getBoundingClientRect();
    if (a.left >= n.left && a.right <= n.right) return;
    const reduce = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    nav.scrollTo({left: nav.scrollLeft + a.left - n.left - 12, behavior: reduce ? 'instant' : 'smooth'});
  };
  // Observe the navigation only, including when it first appears after loading.
  let nav, frame = 0;
  const schedule = () => { cancelAnimationFrame(frame); frame = requestAnimationFrame(revealActive); };
  const navObserver = new MutationObserver(schedule);
  const connect = () => {
    const next = document.querySelector('.nav');
    if (next === nav) return;
    navObserver.disconnect(); nav = next;
    if (nav) { navObserver.observe(nav, {subtree:true, attributes:true, attributeFilter:['aria-current']}); schedule(); }
  };
  new MutationObserver(connect).observe(document.body, {childList:true,subtree:true});
  connect();
})();
