# V5.1 RC4 — Phiếu chi tiết SQL Server sandbox

Kế thừa RC3: thêm 4 bảng (25 bảng nghiệp vụ) NativeForms, NativeDrafts, NativeDocuments, NativeOcr và EvidenceJson trong WorkflowResults.

- Kỳ DETAIL-DEMO riêng, hai thí sinh được cấp phiên demo trong test harness, căn cước gắn cố định mã hồ sơ, số điện thoại mẫu; không tạo tài khoản thí sinh thật.
- Bản nháp có bước, base revision, rowversion chống ghi đè, hết hạn 24 giờ; không vào FIFO. Nộp phiếu xóa nháp và lưu nguyên tử. OTP demo dùng Core, tiêu thụ một lần; nếu SQL rollback phải xác thực OTP mới.
- Toàn bộ khai báo theo revision lưu JSON bất biến, đồng thời lưu 3 lớp x 4 kỳ x 10 môn dưới dạng quan hệ; giữ NULL và không xếp hạng khi thiếu điểm cả năm. Nộp lại chỉ NeedsCorrection đúng rowversion, vào cuối FIFO.
- Chứng từ lưu bytes, kiểm tra loại/giới hạn/chữ ký đầu file, SHA-256, FK phiếu/revision. Chặn sửa tệp lúc cán bộ giữ đầu FIFO. Cán bộ đọc/lưu kết quả OCR dưới lease; OCR được truyền từ fixture, chưa chạy engine. Kết quả không tự công nhận từ OCR, cán bộ nhập dữ liệu so sánh; Core quyết định, lưu ItemsJson và EvidenceJson. Minh chứng học bạ cần bìa và cả 3 lớp khi khai có học bạ.
- Test SQL: sai identity, OTP, stale draft/revision, rollback submit và review, thiếu minh chứng, tài liệu chéo hồ sơ, OCR theo lease, điểm HKI, revision mới, FIFO, hết hạn nháp và đối chiếu RC2 sau thay đổi.
- Chưa tích hợp giao diện/DI Web, chưa chuyển dữ liệu SQLite chính, không xử lý hồ sơ thật. Chưa có cấp mã tra cứu bền vững, quyền động, bổ sung chứng từ giữ nguyên revision, OCR engine/scan file thực tế và audit tài liệu riêng. Dữ liệu giả lập chỉ lưu trên sandbox SQL Server local ngẫu nhiên. Các chính sách này cần hoàn thiện trước khi chuyển Web.
