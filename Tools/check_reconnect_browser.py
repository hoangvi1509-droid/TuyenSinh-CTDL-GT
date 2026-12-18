"""Real local Blazor browser smoke. Uses only synthetic data; never submit admission records.
Run on isolated acceptance server after HTTP/SSR gate. Playwright >=1.48.
"""
import re, sys, shutil
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect

base=sys.argv[1].rstrip("/")
url=urlparse(base)
assert url.scheme=="http" and url.hostname=="127.0.0.1" and url.port and not url.path
with sync_playwright() as p:
    browser=p.chromium.launch(channel="chrome" if shutil.which("google-chrome") else None)
    try:
        page=browser.new_page(viewport={"width":390,"height":844})
        sockets=[]
        def route(ws):
            server=ws.connect_to_server()
            sockets.append((ws,server))
        page.route_web_socket(re.compile(r"/_blazor(?:\?|$)"),route)
        page.goto(base+"/")
        page.locator(".theme-toggle").click()
        expect(page.locator("html")).to_have_attribute("data-theme","dark")
        page.get_by_role("button",name="Bắt đầu đăng ký",exact=True).click()
        page.get_by_role("link",name="Tiếp tục nhập phiếu").click()
        expect(page.get_by_role("heading",name="Hồ sơ dự tuyển của tôi")).to_be_visible()
        expect(page.locator("html")).to_have_attribute("data-theme","dark")
        page.locator(".theme-toggle").click()
        expect(page.locator("html")).to_have_attribute("data-theme","light")
        page.wait_for_timeout(1400)
        page.get_by_role("button",name="Bắt đầu đăng ký",exact=True).click()
        expect(page.get_by_text("Phiếu đăng ký · Bước 1/5",exact=True)).to_be_visible(timeout=15000)
        page.get_by_role("button",name="Điền mẫu",exact=True).click()
        name=page.get_by_label("Họ tên mẫu",exact=True)
        expect(name).to_have_value(re.compile(r"^Thí sinh giả lập WEB-"))
        name.fill("Thí sinh thử kết nối")
        name.press("Tab")
        expect(name).to_have_value("Thí sinh thử kết nối")
        assert sockets,"No WebSocket connected to Blazor"
        page.evaluate("""() => {
            const modal=document.getElementById("components-reconnect-modal");
            window.__reconnectTrace=[];
            new MutationObserver(()=>window.__reconnectTrace.push({
                cls:modal.className, visible:getComputedStyle(modal).display!=="none"
            })).observe(modal,{attributes:true,attributeFilter:["class"]});
        }""")
        previous=len(sockets)
        client,server=sockets[-1]
        # Force one real transport disconnect. The next socket is allowed through unchanged.
        client.close(code=1012,reason="synthetic reconnect test")
        try: server.close(code=1012,reason="synthetic reconnect test")
        except Exception: pass # first close may already have propagated
        page.wait_for_function("window.__reconnectTrace?.some(x=>x.cls.includes('components-reconnect-show') && x.visible)",timeout=20000)
        page.wait_for_function("window.__reconnectTrace?.some(x=>x.cls.includes('components-reconnect-hide') && !x.visible)",timeout=40000)
        assert len(sockets)>previous,"No replacement WebSocket after interruption"
        expect(name).to_have_value("Thí sinh thử kết nối")
        page.get_by_role("button",name="Tiếp tục",exact=True).click()
        expect(page.get_by_text("Phiếu đăng ký · Bước 2/5",exact=True)).to_be_visible(timeout=15000)
        assert page.evaluate("Array.isArray(window.__reconnectTrace)"),"Page was reloaded"
        expect(page.get_by_text(re.compile(r"Đã lưu nháp lúc"))).to_be_visible(timeout=10000)
        page.reload()
        expect(page.get_by_text("Phiếu đăng ký · Bước 2/5",exact=True)).to_be_visible(timeout=15000)
        expect(page.locator(".notice").filter(has_text="Đã khôi phục phiếu nháp từ SQLite.")).to_be_visible()
        page.wait_for_timeout(1400)
        page.get_by_role("button",name="Quay lại",exact=True).click()
        expect(page.get_by_text("Phiếu đăng ký · Bước 1/5",exact=True)).to_be_visible(timeout=15000)
        expect(name).to_have_value("Thí sinh thử kết nối")
        # V4.7: errors across steps, direct focus, partial-year reminder and OTP invalidation.
        birth=page.get_by_label("Ngày sinh (yyyy-MM-dd)",exact=True)
        birth.fill("2008-02-30")
        for next_step in (2,3,4):
            page.get_by_role("button",name="Tiếp tục",exact=True).click()
            expect(page.get_by_text(f"Phiếu đăng ký · Bước {next_step}/5",exact=True)).to_be_visible()
        page.get_by_role("button",name="Tiếp tục",exact=True).click()
        expect(page.locator(".notice").filter(has_text="Chưa thể xác thực: còn 1 mục cần sửa")).to_be_visible()
        page.get_by_role("button",name="Sửa Ngày sinh (yyyy-MM-dd)",exact=True).click()
        expect(page.get_by_text("Phiếu đăng ký · Bước 1/5",exact=True)).to_be_visible()
        expect(birth).to_be_focused()
        birth.fill("2008-01-01")
        page.get_by_role("button",name="Mẫu thiếu điểm cả năm lớp 12",exact=True).click()
        page.locator("label").filter(has_text="Ưu tiên khai báo").locator("select").select_option(label="Gia đình liệt sĩ (mẫu)")
        for next_step in (2,3,4):
            page.get_by_role("button",name="Tiếp tục",exact=True).click()
            expect(page.get_by_text(f"Phiếu đăng ký · Bước {next_step}/5",exact=True)).to_be_visible()
        page.locator("label").filter(has_text="Chứng chỉ ngoại ngữ").locator("select").select_option(label="IELTS")
        band=page.get_by_label("IELTS Overall",exact=True)
        band.fill("6.3")
        band.press("Tab")
        page.get_by_role("button",name="Tiếp tục",exact=True).click()
        expect(page.locator(".notice").filter(has_text="Chưa thể xác thực: còn 1 mục cần sửa")).to_be_visible()
        page.get_by_role("button",name="Sửa IELTS Overall",exact=True).click()
        expect(band).to_be_focused()
        band.fill("6.5")
        band.press("Tab")
        page.get_by_role("button",name="Tiếp tục",exact=True).click()
        expect(page.get_by_text("Phiếu đăng ký · Bước 5/5",exact=True)).to_be_visible()
        expect(page.get_by_text("Không còn lỗi nhập liệu phát hiện được",exact=True)).to_be_visible()
        expect(page.locator(".document-checklist").get_by_text("Chứng nhận gia đình liệt sĩ",exact=True)).to_be_visible()
        expect(page.locator(".document-checklist").get_by_text("IELTS",exact=True)).to_be_visible()
        page.get_by_role("button",name="Gửi OTP mẫu",exact=True).click()
        sms=page.locator(".demo-sms p")
        expect(sms).to_have_text(re.compile(r"^[0-9]{6}$"))
        page.get_by_label("Mã OTP",exact=True).fill(sms.inner_text())
        page.get_by_role("button",name="Xác nhận OTP",exact=True).click()
        expect(page.get_by_text("Đã xác thực",exact=True)).to_be_visible()
        page.locator("summary").filter(has_text="Bước 3 · Quá trình học THPT").click()
        page.get_by_role("button",name="Xem Tình trạng dữ liệu lớp 12",exact=True).click()
        expect(page.get_by_text("Phiếu đăng ký · Bước 3/5",exact=True)).to_be_visible()
        expect(page.locator("label").filter(has_text="Tình trạng dữ liệu lớp 12").locator("select")).to_be_focused()
        for next_step in (4,5):
            page.get_by_role("button",name="Tiếp tục",exact=True).click()
            expect(page.get_by_text(f"Phiếu đăng ký · Bước {next_step}/5",exact=True)).to_be_visible()
        expect(page.get_by_role("button",name="Nộp phiếu để thẩm định",exact=True)).to_be_disabled()
        print("Chromium 390px: multi-step checklist, focus, conditional documents, partial year, OTP reset: PASS")
        # Explicit cancellation removes the SQLite draft, not just the browser fields.
        page.once("dialog",lambda dialog: dialog.accept())
        page.get_by_role("button",name="Hủy phiếu nháp",exact=True).click()
        expect(page.get_by_text("Đã xóa phiếu nháp.",exact=True)).to_be_visible()
        page.reload()
        expect(page.get_by_role("button",name="Bắt đầu đăng ký",exact=True)).to_be_enabled()
        print("Chromium 390px: theme toggle, draft reload, cancel/reload: PASS")
        print("Chromium 390px: forced WebSocket close, modal shown, automatic reconnect, same draft and next step, no reload: PASS")
        # Two independent staff sessions; a second officer cannot take a held FIFO head.
        def staff_page(username,password):
            staff=browser.new_page(viewport={"width":390,"height":844})
            staff.goto(base+"/login")
            staff.get_by_label("Tài khoản",exact=True).fill(username)
            staff.get_by_label("Mật khẩu",exact=True).fill(password)
            staff.get_by_role("button",name="Đăng nhập",exact=True).click()
            expect(staff.get_by_role("button",name="Thẩm định",exact=True)).to_be_visible()
            staff.wait_for_timeout(1400)
            staff.get_by_role("button",name="Thẩm định",exact=True).click()
            expect(staff.get_by_role("heading",name="Phân công thẩm định")).to_be_visible()
            return staff
        officer1=staff_page("canbo","CanBo!Demo22")
        officer2=staff_page("canbo2","CanBo2!Demo22")
        officer1.get_by_role("button",name="Nhận hồ sơ đầu hàng").click()
        expect(officer1.get_by_role("button",name="Nhả hồ sơ")).to_be_visible()
        officer2.get_by_role("button",name="Nhận hồ sơ đầu hàng").click()
        expect(officer2.get_by_role("button",name="Nhận hồ sơ đầu hàng")).to_have_count(0)
        expect(officer2.get_by_text(re.compile(r"cán bộ canbo · giữ đến"))).to_be_visible()
        officer1.get_by_role("button",name="Nhả hồ sơ").click()
        expect(officer1.get_by_role("button",name="Nhận hồ sơ đầu hàng")).to_be_visible()
        officer2.get_by_role("button",name="Cập nhật phân công").click()
        officer2.get_by_role("button",name="Nhận hồ sơ đầu hàng").click()
        expect(officer2.get_by_role("button",name="Nhả hồ sơ")).to_be_visible()
        officer2.get_by_role("button",name="Gia hạn 5 phút").click()
        expect(officer2.locator(".notice").filter(has_text="Đã gia hạn quyền giữ.")).to_be_visible()
        expect(officer2.get_by_role("cell",name="Gia hạn",exact=True)).to_be_visible()
        officer2.get_by_role("button",name="Nhả hồ sơ").click()
        expect(officer2.get_by_role("button",name="Nhận hồ sơ đầu hàng")).to_be_visible()
        print("Chromium 390px: two officers, exclusive FIFO hold, release, handoff, renewal: PASS")
    finally:
        browser.close()
