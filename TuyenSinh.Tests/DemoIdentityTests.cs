using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Web.Services;

namespace TuyenSinh.Tests;

[TestClass]
public class DemoIdentityTests
{
    [TestMethod] public void LabelledVietnameseCardNormalizesDateAndSex()
    {
        var x=DemoIdentityCard.Parse("Mã: CC-MAU-07\nHọ và tên: Trần Mỹ An\nNgày sinh: 29/02/2008\nGiới tính: NU\nNơi thường trú: Xã Mẫu","CC-MAU-07");
        Assert.AreEqual(new DemoIdentityCard("CC-MAU-07","Trần Mỹ An","2008-02-29","Nữ","Xã Mẫu"),x);
    }
    [DataTestMethod]
    [DataRow("Họ tên: Trần An")]
    [DataRow("MA: CC-MAU-08")]
    [DataRow("MA: CC-MAU-07\nNgày sinh: 29/02/2007")]
    [DataRow("MA: CC-MAU-07\nSố: CC-MAU-07")]
    [DataRow("MA: CC-MAU-07\nHọ tên: Trần An\nHO TEN: Tên Khác")]
    [DataRow("MA: CC-MAU-07\nSố thật: 0000 0000 0000")]
    public void RefuseAmbiguousOrIncompatibleText(string raw)
        =>Assert.ThrowsException<ArgumentException>(()=>DemoIdentityCard.Parse(raw,"CC-MAU-07"));
}
