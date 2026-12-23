window.tsShowRegion=async(canvas,content,box)=>{
    const bytes=await content.arrayBuffer();
    const url=URL.createObjectURL(new Blob([bytes]));
    try{
        const img=new Image();
        img.src=url;await img.decode();
        if(!canvas.isConnected)return 0;
        const w=img.naturalWidth,h=img.naturalHeight,scale=Math.min(1,2400/Math.max(w,h));
        canvas.width=Math.round(w*scale);canvas.height=Math.round(h*scale);
        const g=canvas.getContext('2d');
        g.scale(scale,scale);g.drawImage(img,0,0);
        if(!box)return 1;
        const {x,y,width,height}=box;
        if(x<0||y<0||x+width>w||y+height>h||width<=0||height<=0)return 1;
        const margin=Math.max(5,0.15*height);
        g.beginPath();g.rect(x-margin,y-margin,width+2*margin,height+2*margin);
        g.lineWidth=Math.max(4/scale,w/270);g.strokeStyle='#fff';g.stroke();
        g.lineWidth*=0.65;g.strokeStyle='#bd2028';g.stroke();
        g.fillStyle='rgba(252,187,0,.16)';g.fill();
        return 2;
    }finally{URL.revokeObjectURL(url);}
};

// Draw only on a separate canvas. Never write annotations back to the evidence.
(() => {
    const sheets = new WeakMap();
    const validBoxes = (w,h,boxes) => boxes.length>0 && boxes.length<=30 && boxes.every(b =>
        [b.x,b.y,b.width,b.height].every(Number.isInteger) && b.x>=0 && b.y>=0 &&
        b.width>=1 && b.height>=1 && b.x+b.width<=w && b.y+b.height<=h);
    const drawSheet = async (canvas, blob, w, h, boxes, stillCurrent) => {
        const url = URL.createObjectURL(blob);
        try {
            const img = new Image();
            img.src = url;
            await img.decode();
            if (!canvas.isConnected || !stillCurrent() || img.naturalWidth !== w || img.naturalHeight !== h) return false;
            const scale = Math.min(1, 2400/Math.max(w,h));
            canvas.width = Math.ceil(w*scale);
            canvas.height = Math.ceil(h*scale);
            const g = canvas.getContext('2d');
            g.scale(scale,scale);
            g.drawImage(img,0,0);
            boxes.forEach((b,i)=>{
                const m = Math.max(2,b.height*.12),size = Math.max(13/scale,b.height*.78);
                g.lineWidth = 3/scale;
                g.strokeStyle = '#ba2334';
                g.strokeRect(b.x-m,b.y-m,b.width+2*m,b.height+2*m);
                const x=Math.max(0,b.x-2*size-m), y=Math.max(0,b.y+(b.height-1.3*size)/2);
                g.fillStyle='#a51428';
                g.fillRect(x,y,1.85*size,1.3*size);
                g.fillStyle='#fff';
                g.font='bold '+size+'px sans-serif';
                g.textAlign='center';
                g.fillText(String(i+1),x+.925*size,y+size);
            });
            sheets.set(canvas,{img,boxes});
            return true;
        } finally { URL.revokeObjectURL(url); }
    };
    window.tsMarkSheet = async (canvas, stream, w, h, boxes) => {
        if (!validBoxes(w,h,boxes)) return false;
        return drawSheet(canvas,new Blob([await stream.arrayBuffer()]),w,h,boxes,()=>true);
    };
    window.tsMarkLocalSheet = async (canvas, root, expectedName, expectedSize, w, h, boxes) => {
        if (!validBoxes(w,h,boxes)) return false;
        const input=root?.querySelector("input[type=file]"), file=input?.files?.[0];
        if(!file || file.name!==expectedName || file.size!==expectedSize) return false;
        return drawSheet(canvas,file,w,h,boxes,()=>input.isConnected && input.files[0]===file);
    };
    window.tsMarkDetail = (overview, canvas, i) => {
        const state = sheets.get(overview), b = state?.boxes[i];
        if(!b || !canvas.isConnected) return false;
        const {img}=state;
        const x = Math.max(0,b.x-1.6*b.width), y = Math.max(0,b.y-b.height);
        const w = Math.min(img.naturalWidth-x,b.x+2.6*b.width-x);
        const h = Math.min(img.naturalHeight-y,b.y+2*b.height-y);
        const scale=Math.min(900/w,300/h,8);
        canvas.width = Math.ceil(w*scale);
        canvas.height = Math.ceil(h*scale);
        const g=canvas.getContext('2d');
        g.drawImage(img,x,y,w,h,0,0,w*scale,h*scale);
        g.lineWidth=3;
        g.strokeStyle='#ba2334';
        g.strokeRect((b.x-x)*scale-4,(b.y-y)*scale-4,b.width*scale+8,b.height*scale+8);
        return true;
    };
})();
