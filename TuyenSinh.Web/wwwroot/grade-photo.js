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
