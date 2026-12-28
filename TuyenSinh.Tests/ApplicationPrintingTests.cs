using Microsoft.AspNetCore.DataProtection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class ApplicationPrintingTests
{
    [TestMethod] public void OpaqueLocatorCarriesRevision()
    {
        var provider=new EphemeralDataProtectionProvider();
        var key=new PrintKey(12,"HS-MAU-0123",3);
        string t=ApplicationPrinting.Protect(provider,key);
        Assert.IsFalse(t.Contains(key.Code,StringComparison.Ordinal));
        Assert.AreEqual(key,ApplicationPrinting.Read(provider,t));
    }
    [TestMethod] public void InvalidLocatorsAreNotReadable()
    {
        var keys=new EphemeralDataProtectionProvider();
        var t=ApplicationPrinting.Protect(keys,new(3,"HS-1",1));
        Assert.IsNull(ApplicationPrinting.Read(new EphemeralDataProtectionProvider(),t));
        Assert.IsNull(ApplicationPrinting.Read(keys,"?"));
        Assert.IsNull(ApplicationPrinting.Read(keys,new string('A',1025)));
    }
    [TestMethod] public void QrGeneratedAsPngInProcess()
    {
        var bytes=ApplicationPrinting.Qr("http://localhost:5001/print/lookup?ticket=example");
        CollectionAssert.AreEqual(new byte[]{137,80,78,71,13,10,26,10},bytes.Take(8).ToArray());
    }
    [TestMethod] public void BatchSkipsRowsWithoutExamAndRejectsArbitraryOffsets()
    {
        var ws=new AdmissionWorkspace();
        ws.Add(new("A","Tên mẫu","Nhóm A",8,8,9,true));
        foreach(int i in new[]{-1,0,1,20})Assert.AreEqual(0,ApplicationPrinting.Batch(ws,i).Length);
    }
}
