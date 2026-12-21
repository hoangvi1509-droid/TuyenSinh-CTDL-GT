window.exportAdmission = (content) => {const url=URL.createObjectURL(new Blob([content],{type:'application/json;charset=utf-8'})); const a=document.createElement('a');a.href=url;a.download='tuyen-sinh-mo-phong.json';document.body.appendChild(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(url),1000);};
// Browser-local preview only. No upload, no network request to store a document.
document.addEventListener('click',event=>{const button=event.target.closest('[data-local-preview]');if(!button)return;const file=button.closest('.local-document')?.querySelector('input[type=file]')?.files?.[0];const box=button.closest('.local-document');let note=box?.querySelector('[data-local-error]');if(box&&!note){note=document.createElement('p');note.setAttribute('data-local-error','');note.setAttribute('role','status');note.className='check-fail';button.after(note);}const fail=text=>{if(note)note.textContent=text;};fail('');if(!file){fail('Chọn tệp mẫu trước.');return;}if(!['application/pdf','image/jpeg','image/png','image/webp'].includes(file.type)||file.size>10*1024*1024){fail('Chỉ xem PDF/JPG/PNG/WebP tối đa 10 MB.');return;}const url=URL.createObjectURL(file);const a=document.createElement('a');a.href=url;a.target='_blank';a.rel='noopener noreferrer';document.body.appendChild(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(url),120000);});

// V1.5: one file picker for local preview and OCR. Shadow DOM owns the preview;
// Blazor does not manage its children. Revoke object URLs on selection/removal.
class AdmissionDocumentPreview extends HTMLElement {
    constructor(){super();this.attachShadow({mode:'open'});this.url=null;}
    clear(){if(this.url){URL.revokeObjectURL(this.url);this.url=null;}this.shadowRoot.replaceChildren();}
    disconnectedCallback(){this.clear();}
    show(file){
        this.clear();
        const note=document.createElement('p');
        note.setAttribute('role','status');note.style.cssText='font:14px system-ui;color:#465d69;overflow-wrap:anywhere';
        if(!file || !['application/pdf','image/jpeg','image/png','image/webp'].includes(file.type) || file.size<=0 || file.size>10*1024*1024){note.textContent='Hãy chọn ảnh hoặc PDF, tối đa 10 MB.';this.shadowRoot.append(note);return;}
        this.url=URL.createObjectURL(file);
        note.textContent='Đang xem trên máy: '+file.name;
        const link=document.createElement('a');link.href=this.url;link.target='_blank';link.rel='noopener noreferrer';link.textContent='Mở tệp ở kích thước đầy đủ';link.style.cssText='display:block;margin:8px 0;color:#086b65;font:600 14px system-ui';
        this.shadowRoot.append(note,link);
        if(file.type!=='application/pdf'){
            const img=document.createElement('img');img.src=this.url;img.alt='Ảnh giấy tờ đã chọn';img.decoding='async';img.style.cssText='display:block;max-width:100%;height:auto;max-height:65vh;object-fit:contain;border:1px solid #ccd8dc;border-radius:6px';this.shadowRoot.append(img);
        }else{
            const help=document.createElement('p');help.textContent='Tệp PDF sẽ mở trong thẻ mới của trình duyệt. Hãy chọn đúng số trang cần đọc trong biểu mẫu.';help.style.cssText='font:14px system-ui;color:#465d69';this.shadowRoot.append(help);
        }
    }
}
if(!customElements.get('document-preview'))customElements.define('document-preview',AdmissionDocumentPreview);
document.addEventListener('click',event=>{const button=event.target.closest('[data-ocr-preview]');if(!button)return;const source=button.closest('.ocr-source');source?.querySelector('document-preview')?.show(source.querySelector('input[type=file]')?.files?.[0]);});
document.addEventListener('change',event=>{if(event.target.matches('.ocr-source input[type=file]'))event.target.closest('.ocr-source')?.querySelector('document-preview')?.clear();},true);

// Download a private, stored sample document through the active Blazor circuit.
window.downloadStoredDocument = async (filename, stream) => {
    const bytes = await stream.arrayBuffer();
    const url = URL.createObjectURL(new Blob([bytes],{type:'application/octet-stream'}));
    const a = document.createElement('a'); a.href=url; a.download=filename;
    document.body.appendChild(a); a.click(); a.remove(); setTimeout(()=>URL.revokeObjectURL(url),30000);
};

// V3.1: CSV contains synthetic benchmark metrics only.
window.exportExperimentCsv = (content) => {const url=URL.createObjectURL(new Blob(['\uFEFF',content],{type:'text/csv;charset=utf-8'}));const a=document.createElement('a');a.href=url;a.download='thuc-nghiem-ctdl-v31.csv';document.body.appendChild(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(url),1000);};

// Warn before leaving the page while a registration draft (kept only in memory) has been edited.
// Any input inside [data-guard-form] arms the guard; Blazor clears it after the draft is submitted or reset.
(() => {
    let armed = false;
    const arm = event => { if (event.target.closest && event.target.closest('[data-guard-form]')) armed = true; };
    document.addEventListener('input', arm, true);
    document.addEventListener('change', arm, true);
    window.clearUnsavedGuard = () => { armed = false; };
    window.addEventListener('beforeunload', event => { if (!armed) return; event.preventDefault(); event.returnValue = ''; });
})();
