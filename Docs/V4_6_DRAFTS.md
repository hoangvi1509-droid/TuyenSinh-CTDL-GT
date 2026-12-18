# V4.6 RC1 — Khôi phục phiếu nháp và bảo toàn giao diện nhóm

## Phạm vi
- Tích hợp nhánh main tại 62337388 (giao diện V5 của Thanhuoa) và V4.5.1: giữ nguyên app.css, theme-v50.css, theme-dark.css, theme-toggle.js, ảnh/logo và ExamFormFields. Ba tệp xung đột (App.razor, AuthPages.cs, Home.razor) hợp nhất phần theme/logo với luồng không tài khoản và reconnect.
- Không sửa thuật toán Core, các API, bảng nghiệp vụ hiện có; bảng mới candidate_drafts: PK/FK applicant_id, base_revision, etag, saved_utc, expires_utc, payload. FK cascade khi reset; xóa nháp cùng giao dịch nộp phiếu; nháp không vào FIFO hoặc thống kê.
- Tự lưu mỗi 2 giây khi dữ liệu thay đổi và khi chuyển bước. Các trường dùng onchange chỉ được lưu khi đã cập nhật về máy chủ; không đảm bảo ký tự chưa gửi khi đứt mạng. Không lưu thông tin xác thực/OTP/chứng từ. Hủy có xác nhận. Dữ liệu hết hạn sau 7 ngày kể từ lần ghi cuối, thu dọn khi truy cập kho. Không lưu thật. Mã tra cứu vẫn tồn tại tới reset demo.
- Cùng một mã mở nhiều phiên: lần ghi phải khớp ETag; nếu khác, từ chối và yêu cầu tải lại. Cán bộ đổi trạng thái/phiên bản thì nháp cũ không còn hợp lệ. Khi khôi phục phải xác thực OTP mới.
- Không cần migration thủ công; sao lưu kho trước khi thử, tắt bản cũ. SQLite và bản demo loopback vẫn giữ nguyên.
- Giới hạn: nháp plaintext trong kho SQLite cục bộ (chỉ dữ liệu mẫu); chưa có mã hóa at-rest, SMS thật, xóa định kỳ nền, khôi phục mã bí mật, kiểm thử tải đa cán bộ hoặc phê duyệt vận hành.

## Kiểm thử
- 7 phương thức MSTest mới: lưu qua mở lại SQLite và cấp phiên mới; hai mã cách ly; xung đột tab; OTP và transaction; hủy/reset; hết hạn; kiểm tra giới hạn/phân quyền; sửa theo revision.
- Browser Chromium 390px: kiểm tra theme sáng/tối, buộc mất WebSocket và reconnect, chuyển bước, tải lại có nháp, hủy và kiểm tra không còn nháp.
- Chạy nghiệm thu tự động trên GitHub Actions của PR; không đồng nghĩa đã nghiệm thu tại nhà trường.
- Cần kiểm tra thủ công trên desktop/mobile, đặc biệt các trang cán bộ và độ tương phản theme nhóm.

## Đề xuất V4.7
Checklist hồ sơ theo từng bước, chỉ rõ ô còn thiếu, chuyển về đúng bước cần sửa, danh sách chứng từ cần bổ sung. Giữ UI V5 do thành viên phụ trách và không tự thay đổi quy định tuyển sinh thật. Song song chốt ERD/DBMS cùng giảng viên trước khi làm migration quan hệ chuẩn hóa.
