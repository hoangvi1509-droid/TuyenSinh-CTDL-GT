// Sample luminance and Laplacian variance on a bounded canvas. Do not persist images or pixel data.
window.tsPhotoQuality = async (root,checkSkew=false) => {
    const input=root.querySelector("input[type=file]");
    const file=input?.files?.[0];
    if(!file || file.size>10*1024*1024 || !/\.(png|jpe?g|webp)$/i.test(file.name))return null;
    if(/\.(png|jpe?g)$/i.test(file.name)){
        const [w,h]=await tsSheetSize(file);
        if(!w || !h || w>10000 || h>10000 || w*h>25000000 || file!==input.files[0])return null;
    }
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
        let sum=0,square=0,dark=0,bright=0;
        for(let p=0;p<grey.length;p++){
            const j=p*4,value=(77*data[j]+150*data[j+1]+29*data[j+2])>>8;
            grey[p]=value;sum+=value;square+=value*value;
            if(value<48)dark++;
            if(value>222)bright++;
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
        return {width,height,light,highContrast:dark>grey.length*.004 && bright>grey.length*.25,skew:checkSkew?tsSheetSkew(grey,w,h,light):0,contrast:Math.sqrt(Math.max(0,square/grey.length-light*light)),
            sharpness:n?Math.max(0,energy/n-(delta/n)**2):0};
    } catch {return null;}
    finally{URL.revokeObjectURL(url);}
};

window.tsResetUpload = root => {
    const picker = root.querySelector('.single-upload input[type=file]');
    if (!picker) throw new Error('Missing upload control');
    picker.value = '';
};

// Score horizontal alignment of dark strokes on a small grid. Require a clear
// improvement over horizontal before suggesting a new photo. Never rotate the source.
function tsSheetSkew(grey,w,h,mean) {
    const stride=Math.max(1,Math.ceil(Math.max(w,h)/360));
    const cols=Math.ceil(w/stride), rows=Math.ceil(h/stride);
    const points=[];
    for(let y=0;y<rows;y++)for(let x=0;x<cols;x++){
        if(grey[y*stride*w+x*stride]<Math.min(165,mean-38))points.push(y*cols+x);
    }
    if(points.length<120 || points.length>cols*rows*.35)return 0;
    function score(angle) {
        const slope=Math.tan(angle*Math.PI/180);
        const hist=new Int32Array(rows+cols*2);
        let energy=0;
        for(const p of points){
            const row=cols+Math.floor(p/cols)-Math.round((p%cols)*slope);
            energy+=2*hist[row]+1; hist[row]++;
        }
        return energy;
    }
    const straight=score(0);
    let best=straight, degree=0;
    for(let a=-12;a<=12;a++){
        const s=score(a);
        if(s>best){best=s;degree=a;}
    }
    return best>straight*1.25 && Math.abs(degree)>=3?degree:0;
}

// Read only the header before decoding a selected staff JPG/PNG.
async function tsSheetSize(file) {
    const b=new Uint8Array(await file.slice(0,512*1024).arrayBuffer());
    const v=new DataView(b.buffer);
    if(/\.png$/i.test(file.name)){
        if(b.length>=24 && v.getUint32(0)===0x89504e47 && v.getUint32(4)===0x0d0a1a0a &&
           v.getUint32(8)===13 && v.getUint32(12)===0x49484452)return [v.getUint32(16),v.getUint32(20)];
    } else if(b[0]===255 && b[1]===216) {
        let i=2;
        while(i+4<=b.length && b[i++]===255){
            while(b[i]===255)i++;
            const tag=b[i++];
            if(i+2>b.length || tag===218 || tag===217)break;
            const length=v.getUint16(i);
            if(length<2 || i+length>b.length)break;
            if(tag>=192 && tag<=207 && ![196,200,204].includes(tag) && length>=8)
                return [v.getUint16(i+5),v.getUint16(i+3)];
            i+=length;
        }
    }
    return [0,0];
}

window.tsInspectSheet=async root=>{
    const input=root.querySelector('input[type=file]'), file=input?.files?.[0];
    if(!file || !file.size || file.size>10*1024*1024)return 'Hãy chọn một ảnh từ 1 byte đến 10 MB.';
    const [w,h]=await tsSheetSize(file);
    if(!w || !h)return 'Chưa đọc được kích thước ảnh. Hãy lưu lại dạng JPG hoặc PNG.';
    if(w>10000 || h>10000 || w*h>25000000)return 'Ảnh quá lớn. Hãy cắt riêng bảng điểm hoặc giảm xuống dưới 25 megapixel, mỗi cạnh tối đa 10.000 px.';
    if(file!==input.files[0])return '';
    const q=await window.tsPhotoQuality(root,true);
    if(!q)return 'Chưa kiểm tra được ảnh. Hãy xem lại tệp gốc.';
    const notes=[];
    if(Math.max(w,h)<1000)notes.push('Ảnh nhỏ. Hãy chụp gần hơn, giữ đủ các cột điểm.');
    if(q.light<75)notes.push('Ảnh tối. Hãy tăng ánh sáng.');
    if(q.contrast<20 || q.sharpness<45)notes.push('Ảnh có thể bị mờ hoặc thiếu tương phản. Hãy lấy nét vào hàng chữ.');
    if(q.skew)notes.push('Bảng có thể nghiêng khoảng '+Math.abs(q.skew)+'°. Hãy đặt máy song song với trang và chụp lại.');
    return w+' × '+h+' px · '+(notes.join(' ') || 'Chưa thấy dấu hiệu ảnh mờ hoặc nghiêng rõ. Hãy kiểm tra lại từng điểm sau khi đọc.');
};
