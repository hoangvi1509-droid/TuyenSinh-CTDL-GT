# V4.5 RC1 — Cổng thí sinh không tài khoản
## Luồng mới
- GET / (hoặc /candidate) là cổng thí sinh công cộng về mặt phân quyền, chỉ truy cập loopback trong demo. Không có username/password thí sinh.
- POST /candidate/start: CSRF, rate limit, số điện thoại giả lập; cấp mã hồ sơ WEB-... và mã tra cứu bí mật 128 bit. Chỉ hiển thị mã bí mật trong phản hồi no-store, không trong URL. Mã không thể lấy lại bằng mã hồ sơ hay số điện thoại.
- POST /candidate/access: CSRF, rate limit, tra cứu theo hash mã bí mật; lỗi chung cho mã không tồn tại/sai định dạng. Cấp cookie phiên phạm vi đúng một hồ sơ, 30 phút, hết hạn/revoke trên logout, restart yêu cầu nhập lại mã. Không có tài khoản thí sinh.
- /candidate/ho-so: giữ phiếu 5 bước, OTP mẫu gắn nội dung phiếu, tải chứng từ, tra cứu và bổ sung; backend kiểm quyền theo resource và version.
- /login và /staff chỉ cán bộ/admin, không cấp quyền staff từ phiên thí sinh. Không thay đổi thuật toán, quy tắc đối chiếu, FIFO, OCR.
## Dữ liệu và hạn chế
Bảng SQL candidate_access thêm vào schema SQLite v22; applicant_id PK, receipt_hash unique, phone mẫu, created_utc. Snapshot, chứng từ/ocr giữ nguyên. ID WEB- là miền dành riêng; mã cũ HS-TS01/02 giữ bảo vệ, không tự cấp mã tra cứu cho hồ sơ lịch sử. Reset admin xóa mã tra cứu và chứng từ trong cùng transaction, phiên cũ không thể đọc/nộp nếu grant đã xóa. Sao lưu trước khi chạy, không chạy song song bản cũ. Chưa khôi phục mã thất lạc và còn giới hạn demo 500 quyền truy cập, 64 phiên cùng lúc, rate limit chung 12 lượt/phút. Mã là bearer secret — ai có mã có thể mở hồ sơ, không chứng minh danh tính thật; không dùng cho hồ sơ thực. Mất mã cần quy trình hỗ trợ xác minh chính thức; không phát sinh mã từ thông tin công khai.
## Điều kiện trước khi sử dụng thật
Cổng HTTPS, hạ tầng được phê duyệt, dữ liệu thật tách môi trường demo, OTP gửi kênh đã xác minh (không hiển thị trên web), giới hạn theo người dùng/IP và chống spam, quy trình cấp lại/thu hồi mã với xác minh chủ thể, theo dõi sự kiện an toàn không ghi bí mật, TTL/lifecycle theo đợt, kiểm thử truy cập chéo và UAT. Tài khoản cán bộ thật phải được cấp chính thức, không dùng mật khẩu demo.
Tham khảo OWASP Authorization Cheat Sheet và Forgot Password Cheat Sheet về quyền theo tài nguyên và mã ngẫu nhiên lưu an toàn: https://cheatsheetseries.owasp.org/cheatsheets/Authorization_Cheat_Sheet.html ; https://cheatsheetseries.owasp.org/cheatsheets/Forgot_Password_Cheat_Sheet.html
## Nghiệm thu
CI Build, tối thiểu 134 MSTest, HTTP/SSR (ẩn danh, mở mới, mã bí mật, tra cứu lại, CSRF, quyền staff/admin, phiên riêng), SQLite cô lập. Cần browser tương tác thật (mobile, 5 bước, chứng từ, bổ sung, thoát phiên, quay lại) và OCR. V4.6 đề xuất checklist + hỗ trợ nhập phiếu; V5.0 cập nhật thiết kế quan hệ và quyền dựa mã tra cứu/OTP.
