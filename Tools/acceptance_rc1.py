"""Local release gate. Python 3.10+ and .NET 8 SDK required. No live SMS or real data.
Build/test first; start only a private loopback server with an isolated SQLite database.
Never delete the normal v22 database. A failed/absent step never counts as PASS.
"""
from pathlib import Path
import datetime, os, shutil, socket, subprocess, sys, tempfile, time
import urllib.request
import xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[1]
STAMP=datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f')
OUT=ROOT/'Results'/('RC1_'+STAMP)
EXPECTED=191

def main():
    OUT.mkdir(parents=True,exist_ok=False)
    stages=[]
    def record(name,state,detail=''):
        row=f'{name}: {state} {detail}'.strip();stages.append(row);print(row,flush=True)
        (OUT/'summary.txt').write_text('\n'.join(stages)+'\n',encoding='utf-8')
    def run(name,args,timeout=600,env=None):
        with (OUT/(name+'.log')).open('wb') as log:
            result=subprocess.run(args,cwd=ROOT,stdout=log,stderr=subprocess.STDOUT,timeout=timeout,env=env)
        if result.returncode!=0:
            if name in ('build','test','reconnect_browser'):print((OUT/(name+'.log')).read_text(encoding='utf-8',errors='replace')[-8000:],flush=True)
            raise RuntimeError(f'{name} exit {result.returncode}; see {name}.log')
        record(name,'PASS')
    dotnet=shutil.which('dotnet')
    if not dotnet:
        record('SDK','BLOCKED','dotnet not found');record('RELEASE GATE','NOT PASSED');return 1
    env=os.environ.copy();env.pop('TUYENSINH_ACCEPTANCE_DB',None)
    env['DOTNET_CLI_TELEMETRY_OPTOUT']='1'
    env.pop('TUYENSINH_WEB_SQLSERVER',None)
    env['TUYENSINH_STORE_PROVIDER']='Sqlite'
    proc=None
    try:
        run('sdk',[dotnet,'--info'],env=env)
        run('build',[dotnet,'build','TuyenSinh.sln','-c','Release'],env=env)
        run('test',[dotnet,'test','TuyenSinh.sln','-c','Release','--no-build','--logger','trx;LogFileName=rc1.trx','--results-directory',str(OUT)],env=env)
        reports=list(OUT.rglob('*.trx'))
        if not reports:raise RuntimeError('No TRX reports; test evidence missing')
        totals={key:0 for key in ('total','executed','passed','failed')}
        for path in reports:
            root=ET.parse(path).getroot();counter=root.find('.//{*}Counters')
            if counter is None:raise RuntimeError('TRX counters missing')
            for key in totals:totals[key]+=int(counter.attrib.get(key,'0'))
        if totals['total']<EXPECTED or totals['executed']!=totals['total'] or totals['passed']!=totals['total'] or totals['failed']!=0:
            raise RuntimeError(f'Test coverage/failure gate: {totals}; expected at least {EXPECTED} all passed')
        record('TRX','PASS',str(totals))
        with tempfile.TemporaryDirectory(prefix='tuyensinh-rc1-') as tmp:
            db=Path(tmp)/'acceptance.sqlite3'
            # Pick an unused loopback port; a collision causes a failure, not reuse of another server.
            with socket.socket() as sock:sock.bind(('127.0.0.1',0));port=sock.getsockname()[1]
            base=f'http://127.0.0.1:{port}'
            env['TUYENSINH_ACCEPTANCE_DB']=str(db)
            env['ASPNETCORE_ENVIRONMENT']='Development'
            with (OUT/'server.log').open('wb') as log:
                try:
                    # Launch the compiled DLL directly so terminate() stops the actual web process.
                    web=ROOT/'TuyenSinh.Web'
                    proc=subprocess.Popen([dotnet,str(web/'bin/Release/net8.0/TuyenSinh.Web.dll'),'--urls',base],cwd=web,env=env,stdout=log,stderr=subprocess.STDOUT)
                    deadline=time.monotonic()+60
                    while time.monotonic()<deadline:
                        if proc.poll() is not None:raise RuntimeError('Web server exited; see server.log')
                        try:
                            with urllib.request.urlopen(base+'/login',timeout=2) as res:
                                if res.status==200 and 'name="username"' in res.read().decode('utf8'):break
                        except OSError:pass
                        time.sleep(.5)
                    else:raise RuntimeError('Web server not ready within timeout')
                    run('http',[sys.executable,str(ROOT/'Tools/check_http_v22.py'),base],timeout=180,env=env)
                    if env.get('TUYENSINH_BROWSER_RECONNECT')=='1':
                        run('reconnect_browser',[sys.executable,str(ROOT/'Tools/check_reconnect_browser.py'),base],timeout=300,env=env)
                    if proc.poll() is not None or not db.is_file():raise RuntimeError('Isolated SQLite database missing or server stopped')
                    record('isolated SQLite','PASS','test database exists; normal v22 path unused by runner')
                finally:
                    if proc is not None and proc.poll() is None:
                        proc.terminate()
                        try:proc.wait(timeout=15)
                        except subprocess.TimeoutExpired:proc.kill();proc.wait()
        record('AUTOMATED GATE','PASS','Build + MSTest + HTTP/SSR; browser reconnect, submission, upload, correction and reset when enabled; SQL/OCR gate separate')
        return 0
    except Exception as exc:
        record('AUTOMATED GATE','NOT PASSED',str(exc));return 1

if __name__=='__main__':sys.exit(main())
