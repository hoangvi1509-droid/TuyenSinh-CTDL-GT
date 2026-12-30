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

// Plain classroom data, not a replica of a government ID. Create locally, never auto-upload.
window.tsDemoCard=async(root,code)=>{
    const picker=root.querySelector('input[type=file]');
    if(!picker || picker.disabled || !/^CC-MAU-[A-Z0-9-]{1,57}$/.test(code))throw Error();
    const canvas=document.createElement('canvas');
    canvas.width=2240;canvas.height=650;
    const ctx=canvas.getContext('2d');
    ctx.fillStyle='white';ctx.fillRect(0,0,canvas.width,canvas.height);
    ctx.font='52px Arial, sans-serif';ctx.fillStyle='#142a41';
    const lines=['DU LIEU GIA LAP','MA: '+code,'HO TEN: TRAN AN','NGAY SINH: 12/03/2008','GIOI TINH: NAM','THUONG TRU: XA MAU'];
    lines.forEach((line,i)=>ctx.fillText(line,60,80+i*100,2100));
    const blob=await new Promise(resolve=>canvas.toBlob(resolve,'image/png'));
    if(!blob || !picker.isConnected || picker.disabled)throw Error();
    const data=new DataTransfer();
    data.items.add(new File([blob],'can-cuoc-mo-phong.png',{type:'image/png'}));
    picker.files=data.files;picker.dispatchEvent(new Event('change',{bubbles:true}));
};
window.tsDemoCardPreview=async root=>{
    const input=root.querySelector('input[type=file]'),file=input?.files?.[0];
    const preview=root.querySelector('document-preview');
    preview?.clear();
    if(!file || !preview)return;
    const [w,h]=await tsSheetSize(file);
    if(w && h && w<=10000 && h<=10000 && w*h<=25000000 && input.files[0]===file)
        preview.show(file,'Ảnh mô phỏng');
};
