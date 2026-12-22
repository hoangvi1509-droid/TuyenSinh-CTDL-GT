// Sample luminance and Laplacian variance on a bounded canvas. Do not persist images or pixel data.
window.tsPhotoQuality = async root => {
    const input=root.querySelector("input[type=file]");
    const file=input?.files?.[0];
    if(!file || file.size>10*1024*1024 || !/\.(png|jpe?g|webp)$/i.test(file.name))return null;
    const url=URL.createObjectURL(file);
    const image=new Image();
    try {
        image.src=url;
        await image.decode();
        const width=image.naturalWidth,height=image.naturalHeight;
        if(!width||!height||file!==input.files[0]||!input.isConnected)return null;
        const scale=Math.min(1,1280/Math.max(width,height));
        const w=Math.max(1,Math.round(width*scale)),h=Math.max(1,Math.round(height*scale));
        const canvas=document.createElement("canvas");
        canvas.width=w;canvas.height=h;
        const ctx=canvas.getContext("2d",{willReadFrequently:true});
        if(!ctx)return null;
        ctx.fillStyle="white";ctx.fillRect(0,0,w,h);ctx.drawImage(image,0,0,w,h);
        const data=ctx.getImageData(0,0,w,h).data,grey=new Uint8Array(w*h);
        let sum=0,square=0;
        for(let p=0;p<grey.length;p++){
            const j=p*4,value=(77*data[j]+150*data[j+1]+29*data[j+2])>>8;
            grey[p]=value;sum+=value;square+=value*value;
        }
        let delta=0,energy=0,n=0;
        for(let y=1;y<h-1;y++){
            for(let x=1;x<w-1;x++){
                const i=y*w+x;
                const edge=grey[i-1]+grey[i+1]+grey[i-w]+grey[i+w]-4*grey[i];
                delta+=edge;energy+=edge*edge;n++;
            }
        }
        const light=sum/grey.length;
        return {width,height,light,contrast:Math.sqrt(Math.max(0,square/grey.length-light*light)),
            sharpness:n?Math.max(0,energy/n-(delta/n)**2):0};
    } catch {return null;}
    finally{URL.revokeObjectURL(url);}
};

window.tsResetUpload = root => {
    const picker = root.querySelector('.single-upload input[type=file]');
    if (!picker) throw new Error('Missing upload control');
    picker.value = '';
};
