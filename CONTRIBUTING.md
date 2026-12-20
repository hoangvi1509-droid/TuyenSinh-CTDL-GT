# Quy trình phát triển nhóm — V5.0 (đề xuất)

## Nhánh và Pull Request

- `main`: baseline ổn định, chỉ hợp nhất sau phê duyệt của trưởng nhóm.
- `develop`: nhánh tích hợp; tạo nhánh từ phiên bản mới nhất của develop cho mỗi Issue.
- `feature/<issue>-<module>`, `fix/<issue>-<module>`, `docs/<issue>-<topic>`: nhánh công việc ngắn hạn, không dùng chung nhánh cá nhân.
- PR đích develop; PR release từ develop vào main. Không force-push nhánh dùng chung. Chỉ trưởng nhóm hoặc người được ủy quyền merge sau khi review và CI xanh.
- Đây là quy ước nhóm; cấu hình branch protection/ruleset chưa được xác nhận.

## Thành viên nhận bài

1. Vào Issues, chọn nhiệm vụ được trưởng nhóm giao; thống nhất phạm vi với nhóm.
2. Clone repo bằng tài khoản đã được cấp quyền, chọn develop, Fetch/Pull origin.
3. Tạo nhánh riêng từ develop bằng GitHub Desktop.
4. Làm đúng phạm vi; chạy kiểm thử. Commit mô tả ngắn, push và mở PR vào develop; liên kết Issue.
5. Trong PR ghi phần thay đổi, lý do, bằng chứng test, hạn chế, migration nếu có và cách rollback. Chỉ đóng Issue khi sản phẩm được nghiệm thu.

## Kiểm thử và an toàn

- Cổng nghiệm thu hiện tại: `python Tools/acceptance_rc1.py` (.NET 8 SDK, Python 3.10+); CI tự chạy Build Release, MSTest, HTTP/SSR, SQLite tạm và browser smoke khi bật TUYENSINH_BROWSER_RECONNECT=1. Mọi test cũ phải giữ nguyên ý nghĩa, không giảm ngưỡng để che lỗi.
- V5.0 mới là tài liệu thiết kế. Các thay đổi PostgreSQL, Identity, OCR và production phải có PR riêng, kiểm thử riêng.
- Không commit học bạ/CCCD/chứng nhận thật, bản sao database, OTP, API key, mật khẩu thật, log có dữ liệu cá nhân. Repo hiện công khai; cả repo công khai lẫn private đều không phải kho hồ sơ tuyển sinh.
- Không đưa thông tin cá nhân vào Issue, ảnh chụp, PR, CI artifact. Chỉ dùng fixture giả lập; không tự gửi dữ liệu ra ngoài.
- Các primitive bảo mật và thư viện database dùng triển khai đã được thẩm định; thuật toán CTDL&GT tự cài đặt giữ trong Core/Lab với test và phân tích Big-O.
