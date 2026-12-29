// Only draw from the current local file. Discard object URLs immediately after decoding.
window.tsGradePhoto = async (root,x,y,w,h) => {
    const input=root.querySelector("input[type=file]");
    const canvas=root.querySelector("canvas");
    const file=input?.files?.[0];
    if(!file||!canvas||![x,y,w,h].every(Number.isInteger)||w<=0||h<=0)return false;
    const url=URL.createObjectURL(file);
    const img=new Image();
    try {
        img.src=url;
        await img.decode();
        if(!canvas.isConnected||file!==input.files[0]||x<0||y<0||
            x+w>img.naturalWidth||y+h>img.naturalHeight)return false;
        const left=Math.max(0,x-2*w),top=Math.max(0,y-h);
        const width=Math.min(img.naturalWidth-left,x+w*3-left);
        const height=Math.min(img.naturalHeight-top,y+h*2-top);
        const scale=Math.min(960/width,360/height,6);
        canvas.width=Math.ceil(width*scale);
        canvas.height=Math.ceil(height*scale);
        const ctx=canvas.getContext('2d');
        ctx.drawImage(img,left,top,width,height,0,0,width*scale,height*scale);
        ctx.strokeStyle='#087666';
        ctx.lineWidth=3;
        ctx.strokeRect((x-left)*scale-4,(y-top)*scale-4,w*scale+8,h*scale+8);
        return true;
    } catch {return false;}
    finally {URL.revokeObjectURL(url);}
};

// Only mounted inside temporary OCR pickers. The archive never receives this copy.
class SheetEnhancer extends HTMLElement {
    connectedCallback(){
        this.root=this.closest('.grade-photo,.ocr-source');
        if(!this.root)return;
        // Blazor may render the child InputFile after the custom element connects.
        // Listen on the stable wrapper and bind the actual picker on each selection.
        this.changed=event=>{
            if(!event.target.matches('input[type=file]'))return;
            this.input=event.target;
            this.observer.disconnect();
            this.observer.observe(this.input,{attributes:true,attributeFilter:['disabled']});
            this.reset();
        };
        this.observer=new MutationObserver(()=>this.sync());
        this.root.addEventListener('change',this.changed,true);
        const input=this.root.querySelector('input[type=file]');
        if(input?.files?.length)this.changed({target:input});
    }
    disconnectedCallback(){
        this.observer?.disconnect();
        this.root?.removeEventListener('change',this.changed,true);
        this.clear();
    }
    clear(){
        this.ticket=(this.ticket||0)+1;
        if(this.url)URL.revokeObjectURL(this.url);
        if(this.originalUrl)URL.revokeObjectURL(this.originalUrl);
        this.originalUrl=null;
        this.url=this.copy=this.original=null;
        this.replaceChildren();
    }
    reset(){
        const file=this.input.files[0];
        if(file && (file===this.copy || file===this.original) && this.copy){
            this.active=file===this.copy;
            this.show();
            return;
        }
        this.clear();
        if(!file || !/\.(png|jpe?g)$/i.test(file.name) || !file.size || file.size>10485760)return;
        this.original=file;
        this.active=false;
        this.show();
    }
    sync(){
        for(const button of this.querySelectorAll('button'))button.disabled=this.input.disabled || this.working;
    }
    button(title,action){
        const b=document.createElement('button');
        b.type='button';b.className='secondary small';b.textContent=title;
        b.onclick=action;this.append(b);
    }
    show(){
        this.replaceChildren();
        this.working=false;
        this.note=document.createElement('p');
        this.note.setAttribute('aria-live','polite');
        if(!this.copy){
            this.button('Căn thẳng và tăng tương phản',()=>this.prepare());
        }else{
            const img=new Image();
            img.alt='Xem trước bản đã xử lý';img.src=this.url;
            this.append(img);
            this.note.textContent=(this.angle?'Đã căn thẳng khoảng '+Math.abs(this.angle)+'°. ':'Giữ nguyên góc ảnh. ')+
                (this.enhanced?'Đã tăng tương phản. ':'Độ tương phản đã đủ, giữ nguyên. ')+(this.active?'Đang dùng bản đã xử lý. Hãy kiểm tra điểm với bản gốc.':
                'Đang dùng ảnh gốc. Kiểm tra đủ hàng và cột trước khi đổi ảnh.');
            this.button(this.active?'Dùng lại ảnh gốc':'Dùng bản đã xử lý',()=>this.swap());
            this.button('Xem ảnh gốc',()=>{
                img.src=this.originalUrl||(this.originalUrl=URL.createObjectURL(this.original));
                img.alt='Xem trước ảnh gốc';
            });
            this.button('Xem bản đã xử lý',()=>{img.src=this.url;img.alt='Xem trước bản đã xử lý';});
        }
        this.append(this.note);
        this.sync();
    }
    swap(){
        if(this.input.disabled || !this.isConnected)return;
        try{
            const data=new DataTransfer();
            data.items.add(this.active?this.original:this.copy);
            this.input.files=data.files;
            // Native change resets old suggestions and overlay coordinates in both Blazor components.
            this.input.dispatchEvent(new Event('change',{bubbles:true}));
        }catch{this.note.textContent='Không đổi được ảnh trong trình duyệt này. Hãy chọn lại tệp.';}
    }
    async prepare(){
        if(this.input.disabled || this.working)return;
        const source=this.original,ticket=this.ticket;
        const current=()=>this.isConnected && this.ticket===ticket && this.input.files[0]===source;
        this.working=true;this.sync();
        this.note.textContent='Đang tạo bản xem trước trên thiết bị…';
        const canvas=document.createElement('canvas');
        let bitmap;
        try{
            const q=await window.tsPhotoQuality(this.root,true);
            if(!current())return;
            if(!q)throw Error();
            bitmap=await createImageBitmap(source,{imageOrientation:'from-image'});
            if(!current())return;
            const w=bitmap.width,h=bitmap.height;
            if(!w||!h||w>10000||h>10000||w*h>25000000)throw Error();
            this.angle=q.skew;
            const a=-q.skew*Math.PI/180;
            const cw=Math.abs(w*Math.cos(a))+Math.abs(h*Math.sin(a));
            const ch=Math.abs(h*Math.cos(a))+Math.abs(w*Math.sin(a));
            const scale=Math.min(1,3200/Math.max(cw,ch),Math.sqrt(6000000/(cw*ch)));
            canvas.width=Math.ceil(cw*scale);canvas.height=Math.ceil(ch*scale);
            const ctx=canvas.getContext('2d');
            ctx.fillStyle='white';ctx.fillRect(0,0,canvas.width,canvas.height);
            ctx.translate(canvas.width/2,canvas.height/2);ctx.rotate(a);ctx.scale(scale,scale);
            ctx.imageSmoothingQuality='high';
            // Preserve antialiasing on scans that already have dark ink and white paper.
            this.enhanced=!q.highContrast;
            if(this.enhanced)ctx.filter='contrast('+(q.contrast<42?132:112)+'%) brightness('+(q.light<110?112:100)+'%)';
            ctx.drawImage(bitmap,-w/2,-h/2);
            const unchanged=!this.angle && !this.enhanced && scale===1 && source.type==='image/png';
            const blob=unchanged?source:await new Promise(resolve=>canvas.toBlob(resolve,'image/png'));
            if(!current())return;
            if(!blob || blob.size>10485760)throw Error();
            this.copy=new File([blob],'ban-doc-ocr.png',{type:blob.type});
            this.url=URL.createObjectURL(this.copy);
            this.show();
        }catch{
            if(current())this.note.textContent='Chưa tạo được bản đọc. Hãy dùng JPG hoặc PNG nhỏ hơn, tối đa 25 megapixel, hoặc tiếp tục với ảnh gốc.';
        }finally{
            bitmap?.close();canvas.width=canvas.height=0;
            if(current()){this.working=false;this.sync();}
        }
    }
}
if(!customElements.get('sheet-enhancer'))customElements.define('sheet-enhancer',SheetEnhancer);
