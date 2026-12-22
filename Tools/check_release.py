"""Summarize evidence produced by this run only. Exclude user data, URLs, and backup identifiers."""
from pathlib import Path
import re
import sys

checks = [
    ("verify", r"V8\.1: SQL concurrent submissions=13 receipts=12 .* one replay \+ FIFO: PASS","Nộp đồng thời và gửi lại"),
    ("verify", r"V8\.2: verified scheduled backup, persistent restart, skip duplicate, restore latest to separate database: PASS","Lịch sao lưu và phục hồi riêng"),
    ("verify", r"PASS SQL BACKUP CHECKSUM .* BLOB verified","Đối chiếu cả tệp sau khôi phục"),
    ("verify", r"V7\.9: SQL Server n=100000 .*pending=99960 FIFO .* PASS","100.000 dòng mô phỏng"),
    ("browser", r"V7\.8: .*publish once: PASS","Trả lại và duyệt hai cấp"),
    ("browser", r"V8\.3: .*undo: PASS","Đọc ba cột và hoàn tác"),
    ("browser", r"V8\.4: .*invalidate on edit: PASS","Khoanh ô chênh lệch trên ảnh"),
    ("browser", r"V8\.5: .*officer excluded: PASS","Bảng điều hành và quyền truy cập"),
    ("https-pilot", r"V8\.0: pilot startup refused before admin enrolled: PASS","Chặn khởi động khi thiếu quản trị"),
    ("https-pilot", r"V8\.0: .*personal admin TOTP.*disabled shared login: PASS","Đăng nhập cá nhân qua HTTPS"),
    ("https-pilot", r"V9\.0: Chrome trusted TLS, .*staff boundary: PASS","Trình duyệt HTTPS và cách ly hai vai trò"),
]

def verify(folder):
    errors=[]
    report=[]
    for log,pattern,name in checks:
        path=folder/(log+".log")
        ok=path.is_file() and any(re.fullmatch(pattern,s) for s in path.read_text(encoding="utf-8").splitlines())
        report.append(("PASS" if ok else "MISSING")+" · "+name)
        if not ok:
            errors.append(name)
    return report,errors

if __name__=="__main__":
    folder=Path(sys.argv[1])
    report,errors=verify(folder)
    (folder/"release.log").write_text("\n".join(report)+"\n",encoding="utf-8")
    if errors:
        raise SystemExit("Thiếu bằng chứng kiểm thử – "+", ".join(errors))
    print(f"V9.0: {len(report)}/{len(report)} release checks from this run: PASS")
