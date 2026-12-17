using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Core;
namespace TuyenSinh.Tests;
[TestClass] public class RegistrationTests
{
    private const string Phone="0900000001";
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026,1,1,0,0,0,TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow()=>Now;
    }
    private static Applicant Form(string priority="Ưu tiên A (mẫu)")=>new("HS037","Thí sinh mẫu","Nhóm A",8,8.5m,9,false,Registration:new("2008-01-01","THPT mẫu",Phone,priority));
    private static ReviewDocuments Docs()=>new(new("HS037","Thí sinh mẫu","2008-01-01","THPT mẫu",8,8.5m,9),new("HS037","Thí sinh mẫu","2008-01-01","Ưu tiên A (mẫu)","GC01"));
    private static DemoPhoneVerification Confirmed()
    { var v=new DemoPhoneVerification();var code=v.Issue("Demo@12345","HS037",Phone);Assert.IsTrue(v.Confirm(code,"HS037",Phone));return v; }
    [TestMethod] public void PasswordFirst(){var v=new DemoPhoneVerification();Assert.ThrowsException<InvalidOperationException>(()=>v.Issue("bad","HS037",Phone));Assert.IsFalse(v.IsVerified("HS037",Phone));}
    [TestMethod] public void WrongPhoneAndId(){var v=new DemoPhoneVerification();var code=v.Issue("Demo@12345","HS037",Phone);Assert.IsFalse(v.Confirm(code,"HS038",Phone));Assert.IsFalse(v.Confirm(code,"HS037","0900000002"));Assert.IsTrue(v.Confirm(code,"HS037",Phone));Assert.IsFalse(v.IsVerified("HS038",Phone));}
    [TestMethod] public void ExpiryAndResend(){var c=new Clock();var v=new DemoPhoneVerification(c);var code=v.Issue("Demo@12345","HS037",Phone);Assert.ThrowsException<InvalidOperationException>(()=>v.Issue("Demo@12345","HS037",Phone));c.Now=c.Now.AddMinutes(3);Assert.IsFalse(v.Confirm(code,"HS037",Phone));var fresh=v.Issue("Demo@12345","HS037",Phone);Assert.IsTrue(v.Confirm(fresh,"HS037",Phone));}
    [TestMethod] public void FiveAttempts(){var v=new DemoPhoneVerification();var code=v.Issue("Demo@12345","HS037",Phone);for(int i=0;i<5;i++)Assert.IsFalse(v.Confirm("wrong","HS037",Phone));Assert.IsFalse(v.Confirm(code,"HS037",Phone));}
    [TestMethod] public void SubmitRequiresOtpAndConsumes(){var w=new AdmissionWorkspace();Assert.ThrowsException<InvalidOperationException>(()=>w.SubmitRegistration(Form(),new()));Assert.ThrowsException<InvalidOperationException>(()=>w.Add(Form()));var v=Confirmed();w.SubmitRegistration(Form(),v);Assert.AreEqual(1,w.Pending().Length);Assert.IsFalse(v.IsVerified("HS037",Phone));Assert.ThrowsException<InvalidOperationException>(()=>w.Edit(Form() with {Registration=null}));Assert.IsTrue(w.CheckInvariant());}
    [TestMethod] public void ExactMatchAndRank(){var w=new AdmissionWorkspace();w.SubmitRegistration(Form(),Confirmed());Assert.AreEqual(0,w.Rank("Nhóm A",1).Count);Assert.ThrowsException<InvalidOperationException>(()=>w.ReviewNext());var a=w.ReviewNext(Docs());Assert.AreEqual(FileStatus.Verified,a.Status);Assert.IsTrue(a.Check!.Passed);Assert.AreEqual(12,a.Check.Items.Length);Assert.AreEqual(1,w.Rank("Nhóm A",1).Count);}
    [TestMethod] public void MismatchAndCorrection(){var w=new AdmissionWorkspace();w.SubmitRegistration(Form(),Confirmed());var d=Docs();var a=w.ReviewNext(d with {Transcript=d.Transcript! with {Score2=7}});Assert.AreEqual(FileStatus.NeedsCorrection,a.Status);Assert.IsFalse(a.Check!.Passed);Assert.AreEqual(0,w.Rank("Nhóm A",1).Count);w.SubmitRegistration(Form(),Confirmed(),true);Assert.IsNull(w.Find("HS037")!.Check);Assert.AreEqual(FileStatus.Verified,w.ReviewNext(d).Status);Assert.IsTrue(w.CheckInvariant());}
    [TestMethod] public void MissingDocuments(){Assert.IsFalse(DocumentVerifier.Compare(Form(),new(null,null)).Passed);Assert.IsFalse(DocumentVerifier.Compare(Form(),Docs() with {Certificate=null}).Passed);Assert.IsTrue(DocumentVerifier.Compare(Form(RegistrationRules.NoPriority),Docs() with {Certificate=null}).Passed);Assert.IsFalse(DocumentVerifier.Compare(Form(RegistrationRules.NoPriority),Docs()).Passed);}
    [TestMethod] public void NormalizationAndPriority(){var d=Docs();Assert.IsTrue(DocumentVerifier.Compare(Form(),d with {Transcript=d.Transcript! with {Name="  THÍ SINH   MẪU "}}).Passed);Assert.IsFalse(DocumentVerifier.Compare(Form(),d with {Certificate=d.Certificate! with {Category="Ưu tiên B (mẫu)"}}).Passed);}
    [TestMethod] public void InvalidRegistration(){var w=new AdmissionWorkspace();var a=Form();Assert.ThrowsException<ArgumentException>(()=>w.SubmitRegistration(a with {Registration=a.Registration! with {BirthDate="2008-02-30"}},Confirmed()));Assert.AreEqual(0,w.All().Count);}
}
