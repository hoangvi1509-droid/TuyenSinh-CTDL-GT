"""Drives the actual Debug web app on Windows, using a disposable database and synthetic JPG only."""
import os
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect

base=os.environ["ASPNETCORE_URLS"]
url=urlparse(base)
db=Path(os.environ["TUYENSINH_ACCEPTANCE_DB"])
assert url.scheme=="http" and url.hostname=="127.0.0.1" and url.port
assert db.is_absolute() and db.name=="acceptance.sqlite3" and db.parent.name.startswith("tuyensinh-win-")
assert os.environ["TUYENSINH_STORE_PROVIDER"]=="Sqlite"
jpeg=Path("ocr-sample.jpg").resolve()
assert jpeg.exists()
with sync_playwright() as p:
    browser=p.chromium.launch()
    page=browser.new_page(viewport={"width":1440,"height":900})
    try:
        page.goto(base+"/login")
        page.get_by_label("Tài khoản",exact=True).fill("admin")
        page.get_by_label("Mật khẩu",exact=True).fill("QuanTri!Demo22")
        page.get_by_role("button",name="Đăng nhập",exact=True).click()
        reset=page.get_by_role("button",name="Bắt đầu phiên trống",exact=True)
        expect(reset).to_be_visible()
        page.wait_for_timeout(1400)
        reset.click()
        page.get_by_role("button",name="Xác nhận",exact=True).click()
        expect(page.get_by_text("Đã tạo kho demo trống và xóa chứng từ cũ.",exact=True)).to_be_visible(timeout=20000)
        page.get_by_role("button",name="Nhập phiếu đăng ký dự thi",exact=True).click()
        page.get_by_role("button",name="Điền phiếu mẫu",exact=True).click()
        code=page.get_by_label("Số phiếu / mã hồ sơ mẫu",exact=True).input_value()
        page.get_by_label("Lớp 1 · Mật khẩu mẫu").fill("QuanTri!Demo22")
        page.get_by_role("button",name="Xác thực mật khẩu và gửi OTP mẫu").click()
        otp=page.locator(".demo-sms p")
        expect(otp).to_be_visible()
        page.get_by_label("Lớp 2 · Mã OTP").fill(otp.inner_text())
        page.get_by_role("button",name="Xác nhận OTP",exact=True).click()
        page.get_by_role("button",name="Nộp phiếu đăng ký dự thi",exact=True).click()
        page.locator("tr").filter(has_text=code).get_by_role("button",name="Tiến độ / đối chiếu").click()
        tracker=page.locator("dialog.tracking-workspace[open]")
        expect(tracker).to_be_visible()
        assert tracker.evaluate("d=>d.matches(':modal')")
        archive=tracker.locator(".document-archive")
        archive.locator("select").first.select_option(label="Học bạ lớp 12")
        picker=archive.locator(".single-upload input[type=file]")
        picker.set_input_files({"name":"bad.jpg","mimeType":"image/jpeg","buffer":b"\xff\xd8\xff\xd9"})
        check=page.locator("dialog.document-check[open]")
        check.get_by_role("button",name="Kiểm tra nội dung (OCR)").click()
        expect(check).to_contain_text("Chưa xem được ảnh",timeout=20000)
        check.get_by_role("button",name="Bỏ tệp đã chọn").click()
        expect(check).to_have_count(0)
        picker.set_input_files(str(jpeg))
        expect(check).to_contain_text("Chưa chạy OCR")
        check.get_by_role("button",name="Kiểm tra nội dung (OCR)").click()
        expect(check).to_contain_text("Đã kiểm tra nội dung. Chưa lưu chứng từ.",timeout=100000)
        check.get_by_role("button",name="Lưu chứng từ vào SQLite").click()
        expect(archive.get_by_text(jpeg.name,exact=True)).to_be_visible(timeout=20000)
        tracker.get_by_role("button",name="Đóng cửa sổ",exact=True).click()
        expect(tracker).to_have_count(0)
        page.locator("nav.nav").get_by_role("button",name="Thẩm định",exact=True).click()
        page.get_by_role("button",name="Nhận hồ sơ tiếp theo",exact=True).click()
        desk=page.locator("dialog.review-workspace[open]")
        expect(desk).to_be_visible(timeout=30000)
        expect(desk.locator(".review-source document-preview img")).to_be_visible(timeout=30000)
        expect(desk.locator(".review-inputs")).to_be_visible()
        desk.get_by_role("button",name="Xem đối chiếu",exact=True).click()
        result=page.locator("dialog.review-outcome[open]")
        expect(result).to_be_visible()
        result.get_by_role("button",name="Quay lại nhập liệu",exact=True).click()
        expect(desk).to_be_visible()
        page.keyboard.press("Escape")
        expect(desk).to_have_count(0)
        page.get_by_role("button",name="Đối chiếu chi tiết",exact=True).click()
        expect(desk).to_be_visible()
        expect(desk.locator(".review-inputs")).to_be_visible()
        assert page.request.get(base+"/login").ok
        print("WINDOWS DEBUG WEB: malformed JPG, real HTTP JPEG/OCR/save, nested detail and review dialogs, server still reachable: PASS")
        folder=Path(os.environ["LOCALAPPDATA"])/"TuyenSinhBTL"/"ocr-trace.log"
        trace=folder.read_text(encoding="utf-8")
        assert "http-scan-complete" in trace and "http-save-complete" in trace
        assert "image-worker-exit-0" in trace,"Windows native image decoder must run out of process"
        print("WINDOWS isolated image worker and host/HTTP stage trace: PASS")
    finally:
        browser.close()
