"""Fast visual/route smoke for the shared Thanh public auth layout.
Run against a disposable loopback SQLite demo only; no real user records.
"""
import os, shutil, sys
from pathlib import Path
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright, expect

base=sys.argv[1].rstrip("/")
url=urlparse(base)
assert url.scheme=="http" and url.hostname=="127.0.0.1" and url.port and not url.path
db=Path(os.environ["TUYENSINH_ACCEPTANCE_DB"])
assert db.is_absolute() and db.name=="acceptance.sqlite3" and db.parent.name.startswith("tuyensinh-auth-")
assert os.environ.get("TUYENSINH_STORE_PROVIDER")=="Sqlite"
out=Path("Results/auth-portal")
out.mkdir(parents=True,exist_ok=True)

def common(page,kind,desktop):
    expect(page.locator(f"body.thanh-auth.{kind} .auth-lockup .auth-emblem img")).to_be_visible()
    assert page.locator(".auth-emblem img").evaluate("(img) => img.complete && img.naturalWidth > 0"),"Academy logo not loaded"
    expect(page.locator(".auth-card__badge")).to_be_visible()
    expect(page.locator(".auth-brand")).to_have_count(0)
    intro=page.locator(".auth-intro")
    card=page.locator(".auth-card")
    if desktop:
        expect(page.locator(".auth-layout--photo")).to_be_visible()
        assert intro.bounding_box()["x"]+intro.bounding_box()["width"] <= card.bounding_box()["x"]+2,"Desktop card not to the right of intro"
    else:
        assert card.bounding_box()["y"]>=intro.bounding_box()["y"]+intro.bounding_box()["height"],"Mobile card is not stacked"
    assert page.evaluate("document.documentElement.scrollWidth <= innerWidth"),"Horizontal overflow"

with sync_playwright() as p:
    browser=p.chromium.launch(channel="chrome" if shutil.which("google-chrome") else None)
    try:
        page=browser.new_page(viewport={"width":1440,"height":900},reduced_motion="reduce")
        for theme in ("light","dark"):
            response=page.goto(base+"/")
            assert response and response.ok and "no-store" in response.headers["cache-control"]
            if page.locator("html").get_attribute("data-theme")!=theme:
                page.locator(".theme-toggle").click()
            expect(page.locator("html")).to_have_attribute("data-theme",theme)
            common(page,"candidate-portal",True)
            expect(page.get_by_role("heading",name="Đăng nhập",exact=True)).to_be_visible()
            access=page.locator('form[action="/candidate/access"]')
            expect(access.locator('[name="intake"]')).to_have_count(1)
            for field in ("username","password"):
                expect(access.locator(f'[name="{field}"]')).to_be_visible()
            expect(access.locator('[name="password"]')).to_have_attribute("type","password")
            expect(access.locator('[name="__RequestVerificationToken"]')).to_have_count(1)
            page.screenshot(path=out/f"candidate-desktop-{theme}.png",full_page=True,animations="disabled")
            page.get_by_role("link",name="Đăng ký tài khoản thí sinh").click()
            start=page.locator('form[action="/candidate/start"]')
            expect(start.locator('[name="intake"]')).to_have_count(1)
            for field in ("username","password","confirm","invite"):
                expect(start.locator(f'[name="{field}"]')).to_be_visible()
            expect(start.locator('[name="phone"]')).to_have_count(0)
            expect(start.locator('[name="__RequestVerificationToken"]')).to_have_count(1)
            page.get_by_role("link",name="Đăng nhập",exact=True).click()
            page.get_by_role("link",name="Mở hồ sơ bằng mã tra cứu").click()
            expect(access.locator('[name="receipt"]')).to_have_attribute("type","password")
            page.get_by_role("link",name="Cán bộ đăng nhập").click()
            common(page,"staff-login",True)
            expect(page.locator("html")).to_have_attribute("data-theme",theme)
            login=page.locator('form[action="/login"]')
            expect(login.locator('[name="intake"]')).to_have_count(1)
            login.locator("summary").filter(has_text="mã xác thực").click()
            for name in ("username","password","otp"):
                expect(login.locator(f'[name="{name}"]')).to_be_visible()
            expect(login.locator('input[name="__RequestVerificationToken"]')).to_have_count(1)
            page.screenshot(path=out/f"staff-desktop-{theme}.png",full_page=True,animations="disabled")
            page.get_by_role("link",name="Về trang thí sinh").click()
            common(page,"candidate-portal",True)
        page.set_viewport_size({"width":390,"height":844})
        common(page,"candidate-portal",False)
        expect(page.get_by_role("button",name="Đăng nhập",exact=True)).to_be_visible()
        page.screenshot(path=out/"candidate-mobile.png",full_page=True,animations="disabled")
        page.get_by_role("link",name="Cán bộ đăng nhập").click()
        common(page,"staff-login",False)
        page.screenshot(path=out/"staff-mobile.png",full_page=True,animations="disabled")
        page.get_by_role("link",name="Kích hoạt tài khoản được mời").click()
        common(page,"auth-standard",False)
        expect(page.get_by_role("heading",name="Kích hoạt tài khoản")).to_be_visible()
        print("THANH AUTH PORTAL: PASS — candidate /, staff /login, activation, light/dark, desktop/mobile, original forms")
    finally:
        browser.close()
