using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TuyenSinh.Web.Services;
namespace TuyenSinh.Tests;
[TestClass] public class PilotNetworkTests
{
    private const string Origin="https://tuyensinh.lab.test:8443";
    private static PilotNetwork Policy()=>PilotNetwork.Parse(Origin,"192.168.35.10","192.168.35.0/24");
    private static DefaultHttpContext Example()
    {
        var c=new DefaultHttpContext();c.Request.Method="GET";c.Request.Scheme="https";
        c.Request.Host=new HostString("tuyensinh.lab.test",8443);
        c.Connection.LocalIpAddress=IPAddress.Parse("192.168.35.10");c.Connection.LocalPort=8443;
        c.Connection.RemoteIpAddress=IPAddress.Parse("192.168.35.80");return c;
    }
    [TestMethod] public void PrivateSubnetAndMappedAddress()
    {
        var p=Policy();var c=Example();Assert.IsTrue(p.Accept(c));
        c.Connection.RemoteIpAddress=c.Connection.RemoteIpAddress!.MapToIPv6();Assert.IsTrue(p.Accept(c));
        c.Connection.RemoteIpAddress=IPAddress.Parse("192.168.36.1");
        c.Request.Headers["X-Forwarded-For"]="192.168.35.12";Assert.IsFalse(p.Accept(c));
    }
    [TestMethod] public void ClearTextUnexpectedListenerAndHostDenied()
    {
        var p=Policy();var c=Example();c.Request.Scheme="http";Assert.IsFalse(p.Accept(c));
        c=Example();c.Connection.LocalPort=443;Assert.IsFalse(p.Accept(c));
        c=Example();c.Request.Host=new HostString("other.test",8443);Assert.IsFalse(p.Accept(c));
        c=Example();c.Request.Host=new HostString("tuyensinh.lab.test",8000);Assert.IsFalse(p.Accept(c));
    }
    [TestMethod] public void UpgradeAndPostRequireSameOrigin()
    {
        var p=Policy();var c=Example();c.Request.Method="POST";Assert.IsFalse(p.Accept(c));
        c.Request.Headers.Origin=Origin;Assert.IsTrue(p.Accept(c));
        c.Request.Headers.Origin="https://other.test:8443";Assert.IsFalse(p.Accept(c));
        c=Example();c.Request.Headers["Upgrade"]="websocket";Assert.IsFalse(p.Accept(c));
        c.Request.Headers.Origin=Origin;Assert.IsTrue(p.Accept(c));
    }
    [TestMethod] public void RejectBroadNetworksAndWildcardListeners()
    {
        foreach(string bind in new[]{"0.0.0.0","203.0.113.2","::","127.0.0.1"})
            Assert.ThrowsException<InvalidOperationException>(()=>PilotNetwork.Parse(Origin,bind,"192.168.35.0/24"));
        foreach(string net in new[]{"0.0.0.0/0","10.0.0.0/8","192.0.2.0/24","192.168.35.5/24",""})
            Assert.ThrowsException<InvalidOperationException>(()=>PilotNetwork.Parse(Origin,"10.0.0.2",net));
    }
    [TestMethod] public void RejectUnexpectedOriginComponents()
    {
        foreach(string url in new[]{"http://tuyensinh.lab.test","https://192.168.35.2","https://localhost",Origin+"/folder",Origin+"?id=5","https://a:b@internal.test"})
            Assert.ThrowsException<InvalidOperationException>(()=>PilotNetwork.Parse(url,"192.168.35.10","192.168.35.0/24"));
    }
    [TestMethod] public void WorkstationsHaveSeparateLimitsButCannotChooseTheKey()
    {
        var one=Example();var two=Example();
        two.Connection.RemoteIpAddress=IPAddress.Parse("192.168.35.81");
        Assert.AreNotEqual(PilotNetwork.ClientKey(one,true),PilotNetwork.ClientKey(two,true));
        Assert.AreEqual(PilotNetwork.ClientKey(one,false),PilotNetwork.ClientKey(two,false));
        one.Request.Headers["X-Forwarded-For"]="192.168.35.81";
        one.Connection.RemoteIpAddress=IPAddress.Parse("::ffff:192.168.35.80");
        Assert.AreEqual("192.168.35.80",PilotNetwork.ClientKey(one,true));
    }
    [TestMethod] public void BrowserFormRequiresExactSource()
    {
        var policy=Policy();var c=Example();c.Request.Method="POST";
        c.Request.Headers.Origin="null";Assert.IsFalse(policy.Accept(c));
        c.Request.Headers.Origin=Origin;Assert.IsTrue(policy.Accept(c));
        c.Request.Headers.Origin=Origin+"/";Assert.IsFalse(policy.Accept(c));
    }
    [TestMethod] public void RehearsalStaysOnLoopback()
    {
        var p=PilotNetwork.Parse("https://127.0.0.1:55217","127.0.0.1","127.0.0.1/32");
        Assert.IsTrue(p.Clients.Contains(IPAddress.Loopback));
        Assert.IsFalse(p.Clients.Contains(IPAddress.Parse("10.0.0.1")));
    }
}
