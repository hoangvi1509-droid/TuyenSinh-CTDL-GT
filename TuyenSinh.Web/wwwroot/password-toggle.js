/* Show/hide password on the sign-in and sign-up pages. Only changes the input's type on this page;
   the password is never read, stored or sent anywhere by this script. */
(() => {
  document.querySelectorAll('.pw-field').forEach(field => {
    const input = field.querySelector('input'), button = field.querySelector('.pw-toggle');
    if (!input || !button) return;
    const set = (show) => {
      input.type = show ? 'text' : 'password';
      const label = show ? 'Ẩn mật khẩu' : 'Hiện mật khẩu';
      button.setAttribute('aria-pressed', String(show));
      button.setAttribute('aria-label', label);
      button.title = label;
    };
    button.hidden = false;
    button.addEventListener('click', () => {
      const pos = input.selectionStart;
      set(input.type === 'password');
      input.focus();
      try { if (pos !== null) input.setSelectionRange(pos, pos); } catch { /* not supported for this type */ }
    });
    // Hide again before sending, so the browser treats it as a password (save prompt) and it is not left visible on the next page.
    input.form?.addEventListener('submit', () => set(false));
  });
})();
