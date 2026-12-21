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
