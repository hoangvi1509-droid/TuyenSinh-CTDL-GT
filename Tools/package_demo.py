"""Publish and boot a portable, framework-dependent classroom build with a disposable database."""
import hashlib
import os
from pathlib import Path
import shutil
import socket
import subprocess
import tempfile
import time
import urllib.request

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Results" / "TuyenSinh-V12.0-FINAL"


def main():
    if OUT.exists():
        raise SystemExit(f"Output already exists, move it before rebuilding: {OUT}")
    dotnet = shutil.which("dotnet")
    if not dotnet:
        raise SystemExit("Install .NET 8 SDK")
    env = os.environ.copy()
    for key in list(env):
        if key.startswith(("TUYENSINH_", "ASPNETCORE_", "DOTNET_ENVIRONMENT")):
            env.pop(key)
    with tempfile.TemporaryDirectory(prefix="tuyensinh-v12-") as location:
        tmp = Path(location)
        publish = tmp / "demo"
        subprocess.run([dotnet, "publish", "TuyenSinh.Web/TuyenSinh.Web.csproj", "-c", "Release",
                        "-p:UseAppHost=false", "-p:DebugType=None", "-o", str(publish)],
                       cwd=ROOT, check=True, env=env)
        for path in publish.rglob("*"):
            if path.is_file() and (path.name.startswith("appsettings") or path.suffix.lower() in
                                   {".pfx", ".pem", ".db", ".sqlite3", ".bak", ".pdb", ".log", ".key", ".mdf"}):
                path.unlink()
        for asset in ["TuyenSinh.Web.dll", "TuyenSinh.Web.runtimeconfig.json", "TuyenSinh.Core.dll",
                      "wwwroot/operations.css", "wwwroot/reconnect-v451.js", "wwwroot/huong-dan.html"]:
            if not (publish / asset).is_file():
                raise SystemExit("Missing " + asset)
        (publish / "Chay-demo.cmd").write_bytes((
            '@echo off\r\ncd /d "%~dp0"\r\nsetlocal\r\n'
            'set "TUYENSINH_STORE_PROVIDER=Sqlite"\r\nset "TUYENSINH_WEB_SQLSERVER="\r\n'
            'set "TUYENSINH_ACCEPTANCE_DB=%LOCALAPPDATA%\\TuyenSinhBTL\\V12-Demo\\acceptance.sqlite3"\r\n'
            'echo Open http://127.0.0.1:5219/login in your browser. Ctrl+C to stop.\r\n'
            'dotnet TuyenSinh.Web.dll --urls http://127.0.0.1:5219\r\nif errorlevel 1 pause\r\n'
        ).encode("ascii"))
        shutil.copy2(ROOT / "Docs" / "V12_FINAL.md", publish / "HUONG_DAN.md")
        with socket.socket() as sock:
            sock.bind(("127.0.0.1", 0))
            url = f"http://127.0.0.1:{sock.getsockname()[1]}"
        env["TUYENSINH_ACCEPTANCE_DB"] = str(tmp / "acceptance.sqlite3")
        proc = subprocess.Popen([dotnet, "TuyenSinh.Web.dll", "--urls", url], env=env, cwd=publish)
        try:
            for _ in range(100):
                if proc.poll() is not None:
                    raise SystemExit("Published demo exited")
                try:
                    with urllib.request.urlopen(url + "/login", timeout=3) as response:
                        html = response.read().decode("utf-8")
                        if response.status == 200 and "Đăng nhập cán bộ" in html and "current-password" in html and "auth-card" in html:
                            break
                except OSError:
                    pass
                time.sleep(.3)
            else:
                raise SystemExit("Could not open staff login")
            with urllib.request.urlopen(url + "/huong-dan.html", timeout=5) as response:
                html = response.read().decode("utf-8")
                if response.status != 200 or not all(x in html for x in ("Hướng dẫn sử dụng", 'id="thi-sinh"', 'id="can-bo"', 'id="xet-tuyen"')):
                    raise SystemExit("Guide missing")
        finally:
            if proc.poll() is None:
                proc.terminate()
                proc.wait(timeout=20)
        if not (tmp / "acceptance.sqlite3").is_file():
            raise SystemExit("Expected isolated store")
        if any(p.is_file() and p.suffix.lower() in {".db", ".sqlite3", ".log", ".xml.key"} for p in publish.rglob("*")):
            raise SystemExit("Unexpected runtime data")
        digest = []
        for path in sorted(publish.rglob("*")):
            if path.is_file():
                digest.append(hashlib.sha256(path.read_bytes()).hexdigest() + "  " + path.relative_to(publish).as_posix())
        (publish / "SHA256SUMS.txt").write_text("\n".join(digest) + "\n", encoding="utf-8")
        OUT.parent.mkdir(exist_ok=True)
        shutil.copytree(publish, OUT)
        print(f"V12.0: portable demo boot and isolated SQLite PASS ({len(digest)} files)")


if __name__ == "__main__":
    main()
