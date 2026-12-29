using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;
using SkiaSharp;

namespace TuyenSinh.Web.Services;

/// <summary>Compare the lightness of the whole page and of each small region.
/// This is a review hint. It cannot establish identity or document authenticity.</summary>
internal sealed class DocumentImage
{
    private const int Side=128, Block=8;
    private readonly byte[] pixels;
    private readonly double ratio;
    internal int Width { get; }
    internal int Height { get; }

    private DocumentImage(int width,int height,byte[] pixels)
    {
        Width=width;
        Height=height;
        ratio=(double)width/height;
        this.pixels=pixels;
    }

    // Cache only the reduced representation, never file names, profile IDs or originals.
    // A replacement using the same name or database ID cannot reuse the old pixels.
    private static readonly MemoryCache Cache=new(new MemoryCacheOptions { SizeLimit=256 });
    private static readonly object DecodeGate=new();
    internal static DocumentImage? Read(byte[] data)
    {
        if(data.Length is <24 or >SqliteWorkspaceStore.MaxDocumentBytes)return null;
        if(!data.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10}) &&
           !data.AsSpan().StartsWith(new byte[]{255,216,255}))return null;
        var key=Convert.ToHexString(SHA256.HashData(data));
        if(Cache.TryGetValue(key,out DocumentImage? hit))return hit;
        lock(DecodeGate)
        {
            if(Cache.TryGetValue(key,out hit))return hit;
            DocumentImage? result;
            try { result=Decode(data); }
            catch(Exception ex) when(ex is ArgumentException or IOException or OverflowException or InvalidOperationException)
            {
                // A damaged attachment must not suppress other matches or the exact-byte check.
                result=null;
            }
            Cache.Set(key,result,new MemoryCacheEntryOptions { Size=1,AbsoluteExpirationRelativeToNow=TimeSpan.FromMinutes(5) });
            return result;
        }
    }

    private static DocumentImage? Decode(byte[] data)
    {
        using var encoded=SKData.CreateCopy(data);
        using var codec=SKCodec.Create(encoded);
        if(codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png))return null;
        var info=codec.Info;
        if(info.Width<96 || info.Height<96 || info.Width>OcrRasterGuard.MaxSide ||
           info.Height>OcrRasterGuard.MaxSide || (long)info.Width*info.Height>OcrRasterGuard.MaxPixels)return null;
        var format=new SKImageInfo(info.Width,info.Height,SKColorType.Rgba8888,
            info.AlphaType==SKAlphaType.Opaque?SKAlphaType.Opaque:SKAlphaType.Premul);
        using var image=new SKBitmap(format);
        if(codec.GetPixels(format,image.GetPixels())!=SKCodecResult.Success)return null;
        var rgba=image.GetPixelSpan();
        int stride=image.RowBytes;
        // Exact area weights in units of 1/Side of an input pixel. Each cell covers
        // width * height such area units, including partial pixels along its edges.
        var samples=new byte[Side*Side];
        long sum=0,squares=0;
        for(int y=0;y<Side;y++)
        for(int x=0;x<Side;x++)
        {
            int left=x*info.Width,right=left+info.Width,top=y*info.Height,bottom=top+info.Height;
            long weighted=0;
            for(int sy=top/Side;sy*Side<bottom;sy++)
            {
                int dy=Math.Min(bottom,(sy+1)*Side)-Math.Max(top,sy*Side);
                for(int sx=left/Side;sx*Side<right;sx++)
                {
                    int dx=Math.Min(right,(sx+1)*Side)-Math.Max(left,sx*Side);
                    int i=sy*stride+sx*4;
                    int light=((77*rgba[i]+150*rgba[i+1]+29*rgba[i+2]+128)>>8)+255-rgba[i+3];
                    weighted+=light*dx*dy;
                }
            }
            int gray=(int)(weighted/((long)info.Width*info.Height));
            samples[y*Side+x]=(byte)gray;
            sum+=gray;
            squares+=gray*gray;
        }
        double mean=(double)sum/samples.Length;
        if((double)squares/samples.Length-mean*mean<7*7)return null;
        return new(info.Width,info.Height,samples);
    }

    internal bool SimilarTo(DocumentImage other)
    {
        if(Math.Max(ratio,other.ratio)>1.02*Math.Min(ratio,other.ratio))return false;
        // A large local change (e.g. a replacement photo) must not disappear into white margins.
        const int globalLimit=5*5*Side*Side, localLimit=16*16*Block*Block;
        int total=0;
        for(int y=0;y<Side;y+=Block)
        for(int x=0;x<Side;x+=Block)
        {
            int local=0;
            for(int row=0;row<Block;row++)
            for(int col=0;col<Block;col++)
            {
                int i=(y+row)*Side+x+col;
                int d=pixels[i]-other.pixels[i];
                local+=d*d;
            }
            total+=local;
            if(local>localLimit || total>globalLimit)return false;
        }
        return true;
    }
}
