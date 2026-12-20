# V5.1 RC3 — Native SQL workflow (sandbox)

RC3 nối tiếp RC2, thêm 3 bảng (21 bảng nghiệp vụ sandbox, không tính bảng lịch sử migration EF):
- WorkflowLeases: một quyền giữ đầu FIFO mỗi kỳ, token và session lưu SHA-256, thời hạn 2 phút, rowversion hồ sơ.
- WorkflowEvents: nhật ký nghiệp vụ append-only qua service, tham chiếu đúng hàng đợi/kỳ.
- WorkflowResults: mỗi lượt FIFO tối đa một kết quả, cán bộ, ghi chú, kết quả đối chiếu Core.

## Quy tắc
- Chỉ hai kỳ WORKFLOW-DEMO, WORKFLOW-DEMO-2 và mã DEMO- dạng đơn giản; cán bộ demo được cấp phạm vi cố định trong code. Không ghi IMPORT-DEMO. Không nhận dữ liệu thật.
- Mỗi thao tác mở DbContext/transaction riêng, khóa hàng AdmissionPeriods bằng UPDLOCK,HOLDLOCK, đọc đầu FIFO theo Sequence. Không giữ SQL transaction khi người dùng đang đọc hồ sơ. Không bỏ qua đầu FIFO đang giữ.
- Claim tạo token ngẫu nhiên; renew/release/complete xác minh session sống, cán bộ, token, đầu FIFO, phiên bản và rowversion. Khi claim lại sau hết hạn ghi EXPIRE và giữ nguyên đầu FIFO. Không có tác vụ background.
- Nộp lại chỉ NeedsCorrection và đúng rowversion; tạo revision mới, giữ nguyên lịch sử, tăng NextSequence, vào cuối hàng.
- Thẩm định gọi AdmissionWorkspace.ReviewNext cho mẫu đơn giản, không nhận trạng thái kết quả từ caller; kết quả, trạng thái, hàng đợi, lease, audit cùng transaction.
- Luồng ghi chỉ chạy trong --verify, cùng cơ chế sandbox SQL Server local/DB ngẫu nhiên của RC2. Migration thủ công theo mẫu RC2.

## Kiểm thử
NativeWorkflowChecks kiểm tra 2 yêu cầu đồng thời (2 context), từ chối sai role/kỳ/session/token, gia hạn, hết hạn, trả lại, lỗi inject sau SaveChanges trước commit, chống complete 2 lần, stale rowversion, revision bất biến, nộp lại về cuối FIFO, kết quả Core, đối chiếu RC2 sau kiểm thử, migration DOWN/UP. Chạy qua SQL Server CI song song với MSTest web/core.

## Phạm vi còn thiếu
Chưa hỗ trợ ghi phiếu chi tiết 2026, OTP, bản nháp, chứng từ/OCR mới, quyền động, multi-process authentication, khôi phục phiên đăng nhập và phân quyền thật. Chưa có API/Web DI hoặc chuyển kho SQLite; không thay đổi Razor/CSS/UI. Rowversion và lock protocol chỉ bảo vệ các writer tuân thủ service, không phải cấp quyền SQL production.
