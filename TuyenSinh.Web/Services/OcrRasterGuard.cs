using System.Buffers.Binary;

namespace TuyenSinh.Web.Services;

/// <summary>Bound decoded image dimensions before launching native OCR. Compressed size alone is not enough.</summary>
public static class OcrRasterGuard
{
    public const long MaxPixels=25_000_000;
    public const int MaxSide=10_000;
    public static void Check(string path,string extension)
    {
        if(extension is not (".jpeg" or ".jpg" or ".png" or ".webp"))return;
        using var input=File.OpenRead(path);
        Check(input,extension);
    }
    internal static void Check(Stream input,string extension)
    {
        if(extension is not (".jpeg" or ".jpg" or ".png" or ".webp"))return;
        var (width,height)=extension==".png"?Png(input):extension==".webp"?WebP(input):Jpeg(input);
        if(width<=0 || height<=0)
            throw new InvalidOperationException("Không xác định được kích thước ảnh. Hãy lưu lại ảnh dưới dạng JPG hoặc PNG.");
        if(width>MaxSide || height>MaxSide || (long)width*height>MaxPixels)
            throw new InvalidOperationException("Ảnh quá lớn để OCR an toàn (tối đa 25 megapixel). Hãy giảm kích thước hoặc cắt riêng bảng điểm rồi thử lại.");
    }
    private static (int,int) Png(Stream s)
    {
        Span<byte> header=stackalloc byte[24];
        if(s.Length<header.Length)return (0,0);
        s.ReadExactly(header);
        if(!header[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) ||
            !header[12..16].SequenceEqual("IHDR"u8) || BinaryPrimitives.ReadUInt32BigEndian(header[8..12])!=13)
            return (0,0);
        return (BinaryPrimitives.ReadInt32BigEndian(header[16..20]),BinaryPrimitives.ReadInt32BigEndian(header[20..24]));
    }
    private static (int,int) WebP(Stream s)
    {
        Span<byte> h=stackalloc byte[30];
        if(s.Length<25)return (0,0);
        int count=s.Read(h);
        if(count<25 || !h[..4].SequenceEqual("RIFF"u8) || !h[8..12].SequenceEqual("WEBP"u8))return (0,0);
        if(h[12..16].SequenceEqual("VP8X"u8) && count>=30 && (h[20]&2)==0)
            return (1+h[24]+(h[25]<<8)+(h[26]<<16),1+h[27]+(h[28]<<8)+(h[29]<<16));
        if(h[12..16].SequenceEqual("VP8L"u8) && h[20]==0x2f)
        {
            uint bits=BinaryPrimitives.ReadUInt32LittleEndian(h[21..25]);
            return (1+(int)(bits&0x3fff),1+(int)((bits>>14)&0x3fff));
        }
        if(h[12..16].SequenceEqual("VP8 "u8) && count>=30 && h[23]==0x9d && h[24]==1 && h[25]==0x2a)
            return (BinaryPrimitives.ReadUInt16LittleEndian(h[26..28])&0x3fff,BinaryPrimitives.ReadUInt16LittleEndian(h[28..30])&0x3fff);
        return (0,0);
    }
    private static (int,int) Jpeg(Stream s)
    {
        if(s.ReadByte()!=0xff || s.ReadByte()!=0xd8)return (0,0);
        while(s.Position<s.Length)
        {
            if(s.ReadByte()!=0xff)return (0,0);
            int marker;do{marker=s.ReadByte();}while(marker==0xff);
            if(marker<0 || marker is 0 or 0xd8 or 0xd9 or 0xda)return (0,0);
            if(marker==1 || marker is >=0xd0 and <=0xd7)continue;
            int a=s.ReadByte(),b=s.ReadByte();
            if(a<0 || b<0)return (0,0);
            int length=(a<<8)|b;
            long end=s.Position+length-2;
            if(length<2 || end>s.Length)return (0,0);
            if(marker is 0xc0 or 0xc1 or 0xc2 or 0xc3 or 0xc5 or 0xc6 or 0xc7 or 0xc9 or 0xca or 0xcb or 0xcd or 0xce or 0xcf)
            {
                if(length<8)return (0,0);
                s.ReadByte();int h1=s.ReadByte(),h2=s.ReadByte(),w1=s.ReadByte(),w2=s.ReadByte();
                if(h1<0 || h2<0 || w1<0 || w2<0)return (0,0);
                return ((w1<<8)|w2,(h1<<8)|h2);
            }
            s.Position=end;
        }
        return (0,0);
    }
}

