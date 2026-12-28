/* Focus only a visible field in the candidate wizard, without reading values or changing styles. */
window.focusCandidateChecklistField = (label) => {
    const main = document.querySelector('main.candidate-main');
    if (!main) return;
    const controls = main.querySelectorAll('section.panel:not([hidden]) input, section.panel:not([hidden]) select, section.panel:not([hidden]) textarea');
    let target;
    if (label) {
        for (const el of controls) {
            if (!el.getClientRects().length || el.disabled || el.readOnly || el.type === 'hidden') continue;
            const associated = Array.from(el.labels || []).map(l =>
                Array.from(l.childNodes).filter(n => n.nodeType === Node.TEXT_NODE).map(n => n.textContent).join(' ').trim());
            if (el.getAttribute('aria-label') === label || associated.some(t => t === label || (label === 'Xác nhận thông tin khai báo mô phỏng' && t.startsWith(label)))) {
                target = el; break;
            }
        }
    }
    target ||= document.getElementById('candidate-checklist-heading');
    if (target) {target.focus({preventScroll:true});target.scrollIntoView({block:'center',inline:'nearest'});}
};

window.focusPracticeUpload = () => {
    const input = document.querySelector('.candidate-main .document-archive input[type="file"]');
    input?.focus({preventScroll:true});
    input?.scrollIntoView({block:'center'});
};

// Escape and the close button share the same unsaved-edit check in Blazor.
window.tsOpenReviewDesk = dialog => {
    if (!dialog?.isConnected || dialog.open) return;
    const cancel = e => {
        e.preventDefault();
        dialog.querySelector('.focus-close')?.click();
    };
    dialog.addEventListener('cancel',cancel);
    dialog.addEventListener('close',()=>dialog.removeEventListener('cancel',cancel),{once:true});
    window.reviewFilesDialog(dialog,true);
};
