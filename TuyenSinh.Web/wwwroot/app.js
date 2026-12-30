window.exportAdmission = (content) => {const url=URL.createObjectURL(new Blob([content],{type:'application/json;charset=utf-8'})); const a=document.createElement('a');a.href=url;a.download='tuyen-sinh-mo-phong.json';document.body.appendChild(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(url),1000);};
// Browser-local preview only. No upload, no network request to store a document.
document.addEventListener('click',event=>{const button=event.target.closest('[data-local-preview]');if(!button)return;const file=button.closest('.local-document')?.querySelector('input[type=file]')?.files?.[0];if(!file){alert('Chọn tệp mẫu trước.');return;}if(!['application/pdf','image/jpeg','image/png','image/webp'].includes(file.type)||file.size>10*1024*1024){alert('Chỉ xem PDF/JPG/PNG/WebP tối đa 10 MB.');return;}const url=URL.createObjectURL(file);const a=document.createElement('a');a.href=url;a.target='_blank';a.rel='noopener noreferrer';document.body.appendChild(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(url),120000);});

// V1.5: one file picker for local preview and OCR. Shadow DOM owns the preview;
// Blazor does not manage its children. Revoke object URLs on selection/removal.
class AdmissionDocumentPreview extends HTMLElement {
    constructor(){super();this.attachShadow({mode:'open'});this.url=null;}
    clear(){if(this.url){URL.revokeObjectURL(this.url);this.url=null;}this.shadowRoot.replaceChildren();}
    disconnectedCallback(){this.clear();}
    show(file,source='Xem cục bộ'){
        this.clear();
        const note=document.createElement('p');
        note.setAttribute('role','status');note.style.cssText='font:14px system-ui;color:#465d69;overflow-wrap:anywhere';
        if(!file || !['application/pdf','image/jpeg','image/png','image/webp'].includes(file.type) || file.size<=0 || file.size>10*1024*1024){note.textContent='Chọn ảnh/PDF mẫu hợp lệ, tối đa 10 MB.';this.shadowRoot.append(note);return;}
        this.url=URL.createObjectURL(file);
        note.textContent=source+': '+file.name;
        const link=document.createElement('a');link.href=this.url;link.target='_blank';link.rel='noopener noreferrer';link.textContent='Mở chứng từ ở kích thước đầy đủ';link.style.cssText='display:block;margin:8px 0;color:#086b65;font:600 14px system-ui';
        this.shadowRoot.append(note,link);
        if(file.type!=='application/pdf'){
            const img=document.createElement('img');img.src=this.url;img.alt='Ảnh chứng từ mẫu đã chọn';img.style.cssText='display:block;max-width:100%;height:auto;max-height:65vh;object-fit:contain;border:1px solid #ccd8dc;border-radius:6px';this.shadowRoot.append(img);
        }else{
            const help=document.createElement('p');help.textContent='PDF mở bằng trình xem của trình duyệt ở thẻ mới. Chọn đúng số trang OCR trong biểu mẫu.';help.style.cssText='font:14px system-ui;color:#465d69';this.shadowRoot.append(help);
        }
    }
}
if(!customElements.get('document-preview'))customElements.define('document-preview',AdmissionDocumentPreview);
document.addEventListener('click',event=>{const button=event.target.closest('[data-ocr-preview]');if(!button)return;const source=button.closest('.ocr-source');source?.querySelector('document-preview')?.show(source.querySelector('input[type=file]')?.files?.[0]);});
document.addEventListener('change',event=>{if(event.target.matches('.ocr-source input[type=file]'))event.target.closest('.ocr-source')?.querySelector('document-preview')?.clear();},true);

// Download a private, stored sample document through the active Blazor circuit.
window.downloadStoredDocument = async (filename, stream) => {
    const bytes = await stream.arrayBuffer();
    const url = URL.createObjectURL(new Blob([bytes],{type:filename.endsWith('.xlsx')?'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet':'application/octet-stream'}));
    const a = document.createElement('a'); a.href=url; a.download=filename;
    document.body.appendChild(a); a.click(); a.remove(); setTimeout(()=>URL.revokeObjectURL(url),30000);
};


window.showReviewDocument = async (host,name,mime,stream) => {
    const data=await stream.arrayBuffer();
    if(host?.isConnected && !host.closest('dialog:not([open]):not(.review-workspace):not(.tracking-workspace)'))host.show(new File([data],name,{type:mime}),'Đã nộp');
};
window.scrollReviewResult = () => {
    const result=document.getElementById('review-outcome');
    if(result){result.focus({preventScroll:true});result.scrollIntoView({block:'start'});}
};

window.reviewFilesDialog = (dialog,show) => {
    if (!dialog?.isConnected) return;
    if (!show) { dialog.close(); return; }
    if (dialog.open) return;
    dialog.addEventListener('close',()=>dialog.querySelector('document-preview')?.clear(),{once:true});
    dialog.showModal();
};

window.reviewPdfPage = (host,page) => {
    const link=host?.shadowRoot?.querySelector('a');
    if(!link||!host.url||!Number.isInteger(page)||page<1||page>30)return;
    if(host.shadowRoot.querySelector('img'))return;
    link.href=host.url+'#page='+page;
    link.textContent='Mở PDF tại trang '+page;
};


// Native dialog provides keyboard focus, Escape and backdrop without moving the page.
window.tsWorkDialog=(dialog,show)=>{
    if(!dialog?.isConnected)return;
    if(show&&!dialog.open)dialog.showModal();
    if(!show&&dialog.open)dialog.close();
};

// Keep binary data off the interactive SignalR circuit. The File stays in the
// browser until the user explicitly requests OCR or saves it.
const tsDocumentRequests=new WeakMap();
window.tsCancelDocumentRequest=root=>tsDocumentRequests.get(root)?.abort();
window.tsDocumentRequest=async(root,mode,intake,id,revision,version,kind)=>{
    const input=root.querySelector('.single-upload input[type=file]');
    const file=input?.files?.[0];
    if(!file||file.size<1||file.size>10*1024*1024)return {ok:false,message:'Chọn lại tệp hợp lệ, tối đa 10 MB.'};
    const previous=tsDocumentRequests.get(root);
    if(previous)return {ok:false,message:'Lượt xử lý trước chưa hoàn tất.'};
    const controller=new AbortController();
    tsDocumentRequests.set(root,controller);
    const timer=setTimeout(()=>controller.abort(),100000);
    try {
        const opts={credentials:'same-origin',cache:'no-store',signal:controller.signal,redirect:'error'};
        const tokenResponse=await fetch('/documents/upload-token',opts);
        if(!tokenResponse.ok)return {ok:false,message:'Phiên đã hết hạn. Hãy đăng nhập lại.'};
        const {token}=await tokenResponse.json();
        if(!token||file!==input.files[0]||!root.isConnected)return {ok:false,message:'Tệp hoặc phiên đã thay đổi.'};
        const body=new FormData();
        for(const [key,value] of Object.entries({mode,intake,id,revision,version,kind}))body.append(key,String(value));
        body.append('file',file);
        const result=await fetch('/documents/upload',{...opts,method:'POST',headers:{'RequestVerificationToken':token},body});
        if(!(result.headers.get('content-type')||'').includes('application/json'))
            return {ok:false,message:'Máy chủ chưa xử lý được tệp. Hãy kiểm tra phiên và thử lại.'};
        return await result.json();
    }catch(e){
        return {ok:false,message:e.name==='AbortError'?'Đã dừng hoặc quá thời gian.':'Mất kết nối khi xử lý tệp. Hãy thử lại.'};
    }finally{
        clearTimeout(timer);
        if(tsDocumentRequests.get(root)===controller)tsDocumentRequests.delete(root);
    }
};
