"""CI-only rehearsal. Only ephemeral SQL sandbox data, authenticated HTTPS on IPv4 loopback."""
from contextlib import contextmanager
from html.parser import HTMLParser
from http.cookiejar import CookieJar
from pathlib import Path
from urllib.error import HTTPError, URLError
from urllib.parse import urlencode, urlparse
from urllib.request import build_opener, Request, HTTPCookieProcessor, HTTPSHandler, HTTPRedirectHandler, ProxyHandler
import base64, hmac, os, re, secrets, shutil, ssl, subprocess, tempfile, time
from playwright.sync_api import sync_playwright, expect

if os.environ.get("GITHUB_ACTIONS")!="true" or not re.search(
        r"Database=TuyenSinhWebDemo_[0-9a-f]{32};",os.environ.get("TUYENSINH_WEB_SQLSERVER","")):
    raise SystemExit("This rehearsal requires the disposable CI SQL sandbox.")
web=Path(__file__).resolve().parents[1]/"TuyenSinh.Web"
base_env={**os.environ,"ASPNETCORE_ENVIRONMENT":"Production","DOTNET_ENVIRONMENT":"Production",
          "ASPNETCORE_LOGGING__LOGLEVEL__DEFAULT":"Warning"}
boot="http://127.0.0.1:5276"
origin="https://127.0.0.1:55217"
app=["dotnet",str(web/"bin/Release/net8.0/TuyenSinh.Web.dll")]

class Tokens(HTMLParser):
    def __init__(self):
        super().__init__()
        self.value=""
    def handle_starttag(self,tag,attrs):
        a=dict(attrs)
        if tag=="input" and a.get("name")=="__RequestVerificationToken":
            self.value=a.get("value","")
class StopRedirect(HTTPRedirectHandler):
    def redirect_request(self,*args,**kwargs):
        return None

@contextmanager
def run(env,url,client):
    with tempfile.TemporaryFile() as log:
        process=subprocess.Popen(app+(["--urls",boot] if url==boot else []),cwd=web,env=env,stdout=log,stderr=log)
        try:
            for _ in range(90):
                if process.poll() is not None:
                    log.seek(0)
                    lines=log.read().decode("utf-8",errors="replace").splitlines()
                    for s in lines:
                        if "Unhandled exception" in s or ".CheckPilotAdministrator" in s or "at TuyenSinh.Web.Services.PilotNetwork." in s:
                            print(s.split(":")[0][:150])
                    raise RuntimeError("Pilot process exited at startup")
                try:
                    with client.open(url+"/login",timeout=3) as page:
                        if page.status==200:break
                except HTTPError as err:
                    raise RuntimeError("Unexpected pilot HTTP status "+str(err.code)) from None
                except URLError:time.sleep(.5)
            else:raise RuntimeError("Pilot readiness timed out")
            yield
        finally:
            if process.poll() is None:process.terminate()
            try:process.wait(8)
            except subprocess.TimeoutExpired:process.kill();process.wait()

def phone(seed,tick):
    dig=hmac.digest(seed,tick.to_bytes(8,"big"),"sha1")
    off=dig[-1]&15
    return f"{(int.from_bytes(dig[off:off+4],'big')&0x7fffffff)%1000000:06d}"

with tempfile.TemporaryDirectory() as folder:
    root=Path(folder)
    pk=secrets.token_hex(25)
    def cert(*args):
        subprocess.run(["openssl",*args],cwd=root,env={**os.environ,"DEMO_PFX_SECRET":pk},
                       stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,check=True)
    cert("req","-x509","-nodes","-newkey","rsa:2048","-days","1","-subj","/CN=127.0.0.1",
         "-addext","subjectAltName=IP:127.0.0.1","-keyout","key.pem","-out","local.pem")
    cert("pkcs12","-export","-inkey","key.pem","-in","local.pem","-out","local.pfx","-passout","env:DEMO_PFX_SECRET")
    env={**base_env,"TUYENSINH_PILOT_ORIGIN":origin,"TUYENSINH_PILOT_BIND":"127.0.0.1",
         "TUYENSINH_PILOT_CLIENTS":"127.0.0.1/32","TUYENSINH_PILOT_PFX":str(root/"local.pfx"),
         "TUYENSINH_PILOT_PFX_PASSWORD":pk}
    # Without an enrolled administrator no listener is started.
    rejected=subprocess.run(app,cwd=web,env=env,timeout=45,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    assert rejected.returncode!=0 and b"CheckPilotAdministrator" in rejected.stdout, "Expected startup refusal before personal enrollment"
    print("V8.0: pilot startup refused before admin enrolled: PASS")
    invite=secrets.token_hex(28);password=secrets.token_urlsafe(24)
    with run({**base_env,"TUYENSINH_ADMIN_ACTIVATION":invite},boot,build_opener(ProxyHandler({}))):
        with sync_playwright() as p:
            browser=p.chromium.launch(channel="chrome" if shutil.which("google-chrome") else None)
            page=browser.new_page()
            page.goto(boot+"/activate")
            page.locator("[name=username]").fill("admin")
            page.locator("[name=invite]").fill(invite)
            page.get_by_role("button",name="Thiết lập xác thực").click()
            seed=base64.b32decode(page.locator("#setup-key").inner_text())
            page.locator("[name=password]").fill(password)
            page.locator("[name=repeat]").fill(password)
            if time.time()%30>25:time.sleep(5.2)
            page.locator("[name=otp]").fill(phone(seed,int(time.time())//30-1))
            page.get_by_role("button",name="Kích hoạt tài khoản",exact=True).click()
            expect(page.locator("[role=status]")).to_contain_text("Đã kích hoạt")
            browser.close()
    print("V8.0: personal admin enrolled on temporary loopback SQL store: PASS")
    context=ssl.create_default_context(cafile=str(root/"local.pem"))
    jar=CookieJar()
    client=build_opener(ProxyHandler({}),HTTPSHandler(context=context),HTTPCookieProcessor(jar),StopRedirect())
    def request(path,data=None,extra=None):
        req=Request(origin+path,data=urlencode(data).encode() if data is not None else None,headers=extra or {})
        try:r=client.open(req,timeout=20)
        except HTTPError as e:r=e
        with r:return r.status,r.headers,r.read().decode("utf-8",errors="replace")
    def login(user,pw,otp):
        status,_,body=request("/login")
        assert status==200 and "Đã tắt tài khoản mẫu" in body
        parser=Tokens();parser.feed(body);assert parser.value
        status,h,_=request("/login",{"__RequestVerificationToken":parser.value,"username":user,"password":pw,"otp":otp,"intake":"0"},{"Origin":origin})
        assert status in (302,303)
        return urlparse(h.get("Location","")).path
    with run(env,origin,client):
        print("V8.0: certificate-verified HTTPS login page reachable: PASS")
        assert request("/login",extra={"Origin":"https://example.invalid"})[0]==403
        assert request("/login",extra={"Host":"example.invalid"})[0]==403
        assert request("/login",{},{} )[0]==403
        assert login("canbo","CanBo!Demo22","")=="/login"
        assert login("admin",password,phone(seed,int(time.time())//30))=="/staff"
        status,head,_=request("/staff")
        assert status==200 and head.get("X-Frame-Options")=="DENY"
        assert any(c.name=="TuyenSinhBTL.V22.Session" and c.secure for c in jar)
        print("V8.0: trusted loopback HTTPS, allowed host/origin, personal admin TOTP, Secure cookie, disabled shared login: PASS")
