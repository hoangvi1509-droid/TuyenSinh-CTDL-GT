using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class OcrRasterGuardTests
{
    private static byte[] Jpeg(int w,int h) =>
        [0xff,0xd8,0xff,0xe0,0,4,0,0, 0xff,0xc0,0,11,8,(byte)(h>>8),(byte)h,(byte)(w>>8),(byte)w,1,1,0x11,0,0xff,0xd9];
    private static void Check(byte[] data,string ext,bool expected)
    {
        var path=Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path,data);
            if(expected)OcrRasterGuard.Check(path,ext);
            else Assert.ThrowsException<InvalidOperationException>(()=>OcrRasterGuard.Check(path,ext));
        }
        finally{File.Delete(path);}
    }
    [TestMethod] public void JpegNormalAndOversizedDimensionsLieWithinSafeDecodedBudget()
    {
        Check(Jpeg(4000,3000),".jpg",true);
        Check(Jpeg(6000,5000),".jpeg",false);
        Check(Jpeg(1,10001),".jpg",false);
    }
    [TestMethod] public void JpegMissingOrTruncatedFrameRejectedBeforeNativeProcess()
    {
        Check([0xff,0xd8,0xff,0xd9],".jpg",false);
        Check([0xff,0xd8,0xff,0xc0,0,40,8,0,10,0,10],".jpg",false);
    }
    [TestMethod] public void PngDimensionsCheckedWithoutDecodingPixels()
    {
        byte[] p=[137,80,78,71,13,10,26,10,0,0,0,13,73,72,68,82,0,0,5,0,0,0,4,0];
        Check(p,".png",true);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(p.AsSpan(16,4),10001);
        Check(p,".png",false);
    }
}
