"""Run against a LOCAL isolated acceptance server. Creates synthetic receipt grants but no admission records.
Usage: python Tools/check_http_v22.py (default http://localhost:5217).
Verifies HTTP/SSR authorization, not interactive event handlers or production security.
"""
from urllib.request import build_opener, HTTPCookieProcessor, HTTPRedirectHandler, Request
from urllib.error import HTTPError
from urllib.parse import urlencode
from http.cookiejar import CookieJar
from html.parser import HTMLParser
import html, sys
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
    status,headers,_=result;assert status in (302,303,307,308),(status,target);assert urlparse(headers.get('Location','')).path==urlparse(target).path,headers.get('Location')
def login(username,password,destination):
    o=client();d=token(o,'/login');d.update(username=username,password=password);redirect(call(o,'/login',d),destination);return o
# Candidate signup and login. Creates only synthetic access grants in the isolated acceptance DB.
import re
anon=client()
status,_,body=call(anon,'/')
assert status==200 and 'Đăng ký tài khoản' in body and 'name="username"' in body and '0900000001' not in body
status,_,signup=call(anon,'/?register=1')
assert status==200 and "name='confirm'" in signup and "0900000001" not in signup and "name='phone'" not in signup
assert call(anon,'/candidate')[0]==200
redirect(call(anon,'/staff'),'/login')
redirect(call(anon,'/candidate/ho-so'),'/')
assert call(anon,'/candidate/start',{'phone':'0900000001'})[0]==400
assert call(anon,'/candidate/access',{'receipt':'0'*32})[0]==400
status,_,body=call(anon,'/huong-dan.html')
assert status==200 and 'Hướng dẫn sử dụng' in body and 'Không nhập thông tin cá nhân thật' in body
assert 'HS-TS01' not in body and 'HS-TS02' not in body
assert call(anon,'/v98.css')[0]==200
assert call(anon,'/reconnect-v451.css')[0]==200
status,_,script=call(anon,'/reconnect-v451.js');assert status==200 and 'Blazor.reconnect()' in script
status,_,body=call(anon,'/login')
assert status==200 and 'Dành cho cán bộ tuyển sinh và quản trị viên' in body and '/huong-dan.html' in body
assert call(anon,'/login',{'username':'admin','password':'QuanTri!Demo22'})[0]==400
d=token(anon,'/login');d.update(username='thisinh01',password='ThiSinh01!Demo')
redirect(call(anon,'/login',d),'/login')
assert call(anon,'/staff')[0] in (302,303,307,308)
issuer=login("admin","QuanTri!Demo22","/staff")
def issue(identity,phone):
    d=token(issuer,"/admin/candidate-roster")
    d.update(intake="0",rows="CCCD_MAU,DIEN_THOAI_MAU\n"+identity+","+phone)
    status,_,body=call(issuer,"/admin/candidate-roster",d)
    assert status==200,body
    return re.search(r"class='issued-code'>([A-F0-9]{32})<",body).group(1)
invite1=issue("CC-MAU-HTTP-1","0900000001")
invite2=issue("CC-MAU-HTTP-2","0900000002")
bad=client();d=token(bad,"/");d.update(phone="0900000001",invite="0"*32)
redirect(call(bad,"/candidate/start",d),"/")
def start(username,invite):
    password='demo-'+username+'-only'
    o=client();d=token(o,'/');d.update(username=username,password=password,confirm=password,invite=invite)
    code,headers,body=call(o,'/candidate/start',d)
    assert code==200 and 'no-store' in headers.get('Cache-Control',''),code
    assert password not in body and invite not in body
    otp=re.search(r"id='activation-demo-otp'>([0-9]{6})<",body).group(1)
    ticket=re.search(r"name='ticket' value='([A-F0-9]{32})'",body).group(1)
    parser=Tokens();parser.feed(body);d=parser.data;d.update(ticket=ticket,otp=otp)
    if invite==invite1:
        wrong={**d,"otp":"000000" if otp!="000000" else "111111"}
        redirect(call(o,"/candidate/confirm-start",wrong),"/")
    code,headers,body=call(o,"/candidate/confirm-start",d)
    assert code==200 and 'no-store' in headers.get('Cache-Control',''),code
    own=re.search(r'id="applicant-id">([A-Z0-9-]+)<',body).group(1)
    receipt=re.search(r'id="receipt-code" readonly value="([A-F0-9]{32})"',body).group(1)
    assert own.startswith('WEB-')
    return o,own,receipt
one,id1,r1=start('Minh.anh26',invite1)
two,id2,r2=start('Ngoc_Linh',invite2)
bad=client();d=token(bad,'/');d.update(phone='0900000001',invite=invite1)
redirect(call(bad,'/candidate/start',d),'/')
redirect(call(bad,'/admin/candidate-roster'),'/login')
assert id1!=id2 and r1!=r2
for o,own,other,receipt in [(one,id1,id2,r1),(two,id2,id1,r2)]:
    status,_,body=call(o,'/candidate/ho-so')
    assert status==200 and 'Hồ sơ dự tuyển của tôi' in body and 'Tiến độ hồ sơ' in body
    assert 'id="components-reconnect-modal"' in body and 'reconnect-v451.js' in body
    assert own in body and other not in body and receipt not in body
    redirect(call(o,'/staff'),'/denied')
    assert call(o,'/candidate/start',{'phone':'0900000001'})[0]==403
    assert call(o,'/logout',{})[0]==400
    d=token(o,'/logout');redirect(call(o,'/logout',d),'/')
    redirect(call(o,'/candidate/ho-so'),'/')
bad=client();d=token(bad,'/');d['receipt']=id1
status,headers,_=call(bad,'/candidate/access',d)
assert status==302 and headers.get('Location')=='/?lookup=1&error=receipt'
d=token(bad,'/');d['receipt']='0'*32
status,headers,_=call(bad,'/candidate/access',d)
assert status==302 and headers.get('Location')=='/?lookup=1&error=receipt'
fresh=client();d=token(fresh,'/');d['receipt']=r1
redirect(call(fresh,'/candidate/access',d),'/candidate/ho-so')
status,_,body=call(fresh,'/candidate/ho-so');assert status==200 and id1 in body and id2 not in body and r1 not in body
for username,password,is_admin in [('canbo','CanBo!Demo22',False),('admin','QuanTri!Demo22',True)]:
    o=login(username,password,'/staff');status,_,body=call(o,'/staff')
    assert status==200 and 'Quản lý tuyển sinh' in body
    assert 'Việc cần làm' in body and '/huong-dan.html' in body
    assert 'id="components-reconnect-modal"' in body and 'reconnect-v451.js' in body
    assert ('Tài khoản & đợt' in html.unescape(body))==is_admin
    front=body
    status,_,body=call(o,'/staff?tab=tai-khoan');assert status==200
    assert ('Theo dõi đăng ký thí sinh' in body)==is_admin
    assert (bool(re.search(r'data-reg="activated"',body)))==is_admin
    if is_admin:
        for metric,value in {"activated":2,"reopened":1,"invitation":2,"otp":1,"lookup":2,"unknown":0}.items():
            assert re.search(fr'data-reg="{metric}"[^>]*>(?:<!--.*?-->)*{value}<',body),metric
        assert 'data-alert="yes"' in body
        assert not any(secret in body for secret in (invite1,invite2,r1,r2))
    body=front
    assert ('Xóa toàn bộ dữ liệu mẫu' in body)==is_admin;assert ('Tải bản sao lưu' in body)==is_admin
    redirect(call(o,'/candidate/ho-so'),'/denied')
    if not is_admin:
        redirect(call(o,'/admin/candidate-roster'),'/denied')
        redirect(call(o,'/admin/candidate-recovery'),'/denied')
    redirect(call(o,'/candidate/sessions'),'/denied')
    assert call(o,'/candidate/access',{'receipt':r1})[0]==403
    d=token(o,'/logout');redirect(call(o,'/logout',d),'/login')
again=client()
d=token(again,'/')
d.update(username='MINH.ANH26',password='incorrect-password')
assert call(again,'/candidate/access',d)[1].get('Location')=='/?error=1'
redirect(call(again,'/candidate/ho-so'),'/')
d.update(password='demo-Minh.anh26-only')
redirect(call(again,'/candidate/access',d),'/candidate/ho-so')
status,_,body=call(again,'/candidate/ho-so')
assert status==200 and id1 in body and id2 not in body
redirect(call(again,'/staff'),'/denied')
print('HTTP/SSR: public entry, username signup, wrong password, candidate login, backup receipts, CSRF, two isolated candidate sessions, reopen, staff/admin routes, logout, guide: PASS')
# Rotate both secrets, including sessions created by backup code.
def rotate(o,path,fields):
    d=token(o,path)
    d.update(fields)
    status,headers,body=call(o,path,d)
    assert status==200 and 'no-store' in headers.get('Cache-Control',''),status
    assert fields['password'] not in body and r1 not in body
    return re.search(r"id='new-receipt' readonly autocomplete='off' value='([A-F0-9]{32})'",body).group(1)

assert call(again,'/candidate/password',{})[0]==400
changed=rotate(again,'/candidate/password',dict(current="demo-Minh.anh26-only",password="second-test-password",confirm="second-test-password"))
assert changed!=r1
for session in (again,fresh):
    redirect(call(session,'/candidate/ho-so'),'/')
print('V9.5: password change, one-time display and session revocation: PASS')
recover=client()
assert call(recover,'/candidate/recover',{})[0]==400
assert call(fresh,'/candidate/recover')[0]==200
def reenter(user,secret,expected):
    o=client()
    d=token(o,'/')
    d.update(username=user,password=secret)
    status,h,_=call(o,'/candidate/access',d)
    if expected is None:
        assert status==302 and h.get('Location')=='/?error=1'
    else:
        assert status==302 and h.get('Location')=='/candidate/ho-so'
        status,_,body=call(o,'/candidate/ho-so')
        assert status==200 and expected in body
    return o
previous=reenter('minh.anh26','second-test-password',id1)
new_fields=dict(intake='0',username='minh.anh26',password='reset-demo-pass',confirm='reset-demo-pass')
bad_pair=token(recover,'/candidate/recover')
bad_pair.update(new_fields,receipt=r2)
assert call(recover,'/candidate/recover',bad_pair)[1].get('Location')=='/candidate/recover?error=1'
new_code=rotate(recover,'/candidate/recover',dict(new_fields,receipt=changed))
assert new_code not in (r1,changed,r2)
redirect(call(previous,'/candidate/ho-so'),'/')
reenter('minh.anh26','second-test-password',None)
reenter('minh.anh26','reset-demo-pass',id1)
print('V9.6: recovery bound to username and private receipt, relogin and old session rejection: PASS')

assert call(issuer,'/admin/candidate-recovery',{})[0]==400
desk=token(issuer,'/admin/candidate-recovery')
desk.update(intake='0',username='minh.anh26',identity='CC-MAU-HTTP-1')
assert call(issuer,'/admin/candidate-recovery',desk)[1].get('Location')=='/admin/candidate-recovery?error=1'
desk.update(verified='yes',intake='1')
assert call(issuer,'/admin/candidate-recovery',desk)[1].get('Location')=='/admin/candidate-recovery?error=1'
print('V9.8: admin desk CSRF, intake and manual verification enforcement: PASS')
