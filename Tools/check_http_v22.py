"""Run against a LOCAL running V2.2 server. No admission records are modified.
Usage: python Tools/check_http_v22.py (default http://localhost:5217).
Verifies HTTP/SSR authorization, not interactive event handlers or production security.
"""
from urllib.request import build_opener, HTTPCookieProcessor, HTTPRedirectHandler, Request
from urllib.error import HTTPError
from urllib.parse import urlencode
from http.cookiejar import CookieJar
from html.parser import HTMLParser
import sys
from urllib.parse import urlparse
BASE=sys.argv[1].rstrip("/") if len(sys.argv)>1 else "http://localhost:5217"
parsed=urlparse(BASE)
if parsed.scheme!="http" or parsed.hostname not in ("localhost","127.0.0.1") or parsed.username or parsed.password or parsed.path or parsed.query or parsed.fragment:
    raise SystemExit("Only a local HTTP server is supported.")
class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self,*args,**kwargs):return None
class Tokens(HTMLParser):
    def __init__(self):super().__init__();self.data={}
    def handle_starttag(self,tag,attrs):
        a=dict(attrs)
        if tag=='input' and a.get('type')=='hidden' and a.get('name')=='__RequestVerificationToken':self.data[a['name']]=a.get('value','')
def client():return build_opener(HTTPCookieProcessor(CookieJar()),NoRedirect())
def call(opener,path,data=None):
    req=Request(BASE+path,data=urlencode(data).encode() if data is not None else None)
    try:
        with opener.open(req,timeout=20) as r:return r.status,r.headers,r.read().decode('utf-8',errors='replace')
    except HTTPError as r:return r.code,r.headers,r.read().decode('utf-8',errors='replace')
def token(opener,path):
    code,_,body=call(opener,path);assert code==200,(path,code);p=Tokens();p.feed(body);assert p.data;return p.data
def redirect(result,target):
    status,headers,_=result;assert status in (302,303,307,308),(status,target);assert target in headers.get('Location',''),headers.get('Location')
def login(username,password,destination):
    o=client();d=token(o,'/login');d.update(username=username,password=password);redirect(call(o,'/login',d),destination);return o
anon=client();redirect(call(anon,'/'),'/login');redirect(call(anon,'/candidate'),'/login')
status,_,body=call(anon,'/huong-dan.html')
assert status==200 and 'Hướng dẫn sử dụng' in body and 'Không nhập thông tin cá nhân thật' in body
assert 'HS-TS01' not in body and 'HS-TS02' not in body
assert call(anon,'/theme-v44.css')[0]==200
status,_,body=call(anon,'/login')
assert status==200 and '/huong-dan.html' in body
assert call(anon,'/login',{'username':'admin','password':'QuanTri!Demo22'})[0]==400
for username,password in [('thisinh01','ThiSinh01!Demo'),('thisinh02','ThiSinh02!Demo')]:
    o=login(username,password,'/candidate');status,_,body=call(o,'/candidate');assert status==200 and 'Hồ sơ dự tuyển của tôi' in body
    assert 'Việc cần làm' in body and '/huong-dan.html#thi-sinh' in body
    own='HS-TS01' if username=='thisinh01' else 'HS-TS02';other='HS-TS02' if own=='HS-TS01' else 'HS-TS01';assert own in body and other not in body
    redirect(call(o,'/'),'/denied');assert call(o,'/logout',{})[0]==400
    d=token(o,'/logout');redirect(call(o,'/logout',d),'/login');redirect(call(o,'/candidate'),'/login')
for username,password,is_admin in [('canbo','CanBo!Demo22',False),('admin','QuanTri!Demo22',True)]:
    o=login(username,password,'/');status,_,body=call(o,'/');assert status==200 and 'Quản lý hồ sơ tuyển sinh' in body
    assert 'Bạn muốn làm gì hôm nay?' in body and '/huong-dan.html' in body
    assert ('Bắt đầu phiên trống' in body)==is_admin;assert ('Xuất JSON phiên làm việc' in body)==is_admin
    redirect(call(o,'/candidate'),'/denied');d=token(o,'/logout');redirect(call(o,'/logout',d),'/login')
print('HTTP/SSR: anonymous denial, CSRF, two candidate accounts, role routes, admin controls, logout, V4.4 guide and shortcuts: PASS')
