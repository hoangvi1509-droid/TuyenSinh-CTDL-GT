# V5.0 — Decision register và bảng duyệt

Ngày cập nhật: 18/12/2026. Đây là danh sách **đề xuất**, không phải quyết định của trường. Các nội dung đã có từ yêu cầu người dùng (không tài khoản thí sinh; bảo toàn giao diện; dữ liệu giả lập; GitHub PR) được giữ làm baseline. Chưa có sự phê duyệt nghiệp vụ/hạ tầng.

| ID | Vấn đề | Đề xuất hiện tại / lựa chọn thay thế | Ai cần duyệt | Trạng thái |
|---|---|---|---|---|
| D01 | DBMS cho V5.1 | SQL Server + EF Core được trưởng nhóm chọn cho V5.1 sandbox; SQLite vẫn là kho web hiện hành. Edition/hạ tầng pilot chưa chốt | Trưởng nhóm + giảng viên/đơn vị IT | ĐÃ CHỌN cho sandbox; pilot CHỜ |
| D02 | Runtime | Giữ .NET 8 bản chạy; chọn runtime được hỗ trợ khi chuẩn bị pilot, lên phiên bản mới theo PR riêng | Trưởng nhóm + IT | CHỜ |
| D03 | Định danh, số hồ sơ/nguyện vọng | Không tài khoản thí sinh (đã yêu cầu); xác định số hồ sơ theo đợt, kiểm tra trùng/lookup khi được phép, không coi số điện thoại là định danh | Chủ nghiệp vụ + phụ trách dữ liệu | CHỜ quy tắc |
| D04 | Đợt/rule version | Đợt riêng, rule bất biến đã dùng; mốc mở/đóng, quy tắc bổ sung sau đóng và danh mục chính thức cần xác nhận | Chủ nghiệp vụ | CHỜ |
| D05 | FIFO và lease | V4.8 strict FIFO, 5 phút gia hạn mẫu, một head/đợt. Không thay bằng SKIP LOCKED hoặc Max-Heap. Định lượng lease và song song giữa đợt cần duyệt | Trưởng nhóm + cán bộ | CHỜ ngoại lệ |
| D06 | Quyền cán bộ | Scope theo đợt và giữ đúng hồ sơ; quyền đọc hồ sơ lịch sử, lưu trữ, sửa hộ, revoke và admin cần xác nhận. Quyền mặc định từ chối khi chưa có policy | Chủ nghiệp vụ | CHỜ |
| D07 | Phê duyệt nhiều cấp | Module tùy chọn, không bật hoặc gán quyết định thật; quy tắc tách người kiểm tra/người duyệt do trường xác nhận | Chủ nghiệp vụ | CHỜ |
| D08 | Chứng từ và OTP | Kho riêng/quarantine/scan, OTP qua kênh được duyệt; thời điểm cho nộp chứng từ sau submit, freeze evidence set và hiệu lực OTP; bổ sung chứng từ tạo set mới | Chủ nghiệp vụ + IT | CHỜ |
| D09 | Cấp lại mã thất lạc | Không tự cấp lại theo tên/phone/public code; quy trình hỗ trợ có xác minh chủ thể, revoke grant cũ | Đơn vị tuyển sinh + bảo mật | CHỜ |
| D10 | Legacy/migration | Mapping demo, không nhập secret/lease cũ, đánh dấu thiếu snapshot; retention và quyền dữ liệu lịch sử cần duyệt | Trưởng nhóm + IT | CHỜ |
| D11 | Dữ liệu và vận hành | Chỉ fixture; phê duyệt mục đích, thời hạn lưu, hạ tầng, nhà cung cấp, quyền, backup/restore, RPO/RTO, SLA, UAT trước dữ liệu thật | Học viện/đơn vị phụ trách | CHỜ |
| D12 | CTDL&GT | Giữ Core/Lab và giảng giải thuật toán, SQL là lớp persistence; không biến SQL/ORM thành bài giải thay cấu trúc dữ liệu tự cài; tiêu chí học phần cần giảng viên duyệt | Giảng viên + trưởng nhóm | CHỜ xác nhận |

## Bảng lựa chọn DBMS (định tính, cần thử nghiệm)

| Tiêu chí | PostgreSQL phương án so sánh | SQL Server đã chọn cho sandbox | SQLite hiện tại |
|---|---|---|---|
| Đích thiết kế | CSDL quan hệ trên server | CSDL quan hệ trên server | Snapshot demo local |
| Các việc cần chứng minh | Composite FK, partial uniqueness, transaction lock, EF mapping, import | Composite FK, unique/filtered index, transaction lock, EF mapping, import | Baseline existing 162 test, không coi là server multi-user |
| Triển khai | Chốt môi trường cài và vận hành với IT | Chốt edition/license và hạ tầng với IT | Không đổi file nguồn |
| Rủi ro | Công cụ và kiến thức vận hành provider mới | Phụ thuộc môi trường/edition được chọn | Snapshot version toàn kho, không phù hợp mục tiêu quan hệ chuẩn hóa |

Không khẳng định khả năng tương thích/chi phí của phiên bản cụ thể khi chưa kiểm tra; V5.1 cần proof-of-concept trên provider đã chọn. Không cài DB hoặc đổi target framework ở V5.0.

## Mẫu xác nhận trưởng nhóm

- [x] D01: SQL Server + EF Core (lựa chọn của trưởng nhóm cho V5.1 thử nghiệm).
- [ ] G1: duyệt ERD logic, use cases, ma trận quyền để thử nghiệm **dữ liệu mô phỏng**.
- [ ] Cho phép V5.1 dựng sandbox độc lập và migration dry-run (không đổi kho cũ).
- [ ] Xác nhận danh sách 10 thành viên và scope nhiệm vụ; username GitHub cung cấp riêng, không đoán.
- [ ] Điều kiện chưa rõ chuyển thành backlog; không chặn thao tác học tập không liên quan, nhưng chặn triển khai thật.

Ghi chú: 18/12/2026 trưởng nhóm chọn SQL Server; các mục G1 khác, quy chế và pilot chưa phê duyệt.
