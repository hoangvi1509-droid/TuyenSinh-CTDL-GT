# V5.0 — Kiến trúc và phạm vi nghiệp vụ (bản đề xuất)

Trạng thái: thiết kế để review, chưa phải bản production. Tham chiếu Issue #2 và baseline V4.3 + PR #1 (130/130 MSTest, HTTP/SSR trên SQLite thử nghiệm). Không thay đổi mã chạy hoặc schema trong PR tài liệu này.

## 1. Hiện trạng và mục tiêu

Nguồn hiện tại: TuyenSinh.Core/Models.cs, Registration.cs; TuyenSinh.Web/Program.cs, Services/SqliteWorkspaceStore.cs, Services/CandidateWorkspace.cs. Core quản lý Applicant với Pending/NeedsCorrection/Verified/Archived, Revision, Registration, Evidence, Check. SQLite lưu toàn bộ workspace thành snapshot JSON, documents chứa BLOB và ocr_results theo trang. Lưu có version chung; tài khoản demo gắn mã hồ sơ cố định, OTP hiển thị tại chỗ, HTTP chỉ loopback. Không vận hành với dữ liệu thật.

Mục tiêu: bảo toàn ba yêu cầu gốc (phiếu đăng ký, xác thực điện thoại, đối chiếu chứng từ) và lịch sử, chuyển lưu trữ sang quan hệ chuẩn hóa, hỗ trợ nhiều phiên làm việc, tách cổng nghiệp vụ khỏi phòng học. Không mặc định V4.3 mô phỏng là quy chế chính thức.

## 2. ADR-001 — Modular monolith

Đề xuất một ứng dụng ASP.NET Core/Blazor với phân lớp rõ. PostgreSQL + EF Core cho persistence, ASP.NET Core Identity cho tài khoản, nhà cung cấp SMS được Học viện duyệt, private file/object storage, OCR worker nội bộ. Chọn SDK/runtime còn được hỗ trợ khi chuẩn bị pilot; giai đoạn baseline giữ .NET 8. Không cần microservices ngay. Chưa thêm package hay hạ tầng.

```mermaid
flowchart TB
  C[Thí sinh] --> W[Web Blazor]
  S[Cán bộ] --> W
  A[Quản trị] --> W
  W --> P[Application services + resource authorization]
  P --> D[Domain: hồ sơ, thẩm định, workflow]
  P --> I[Identity / OTP adapter]
  P --> R[EF Core repositories]
  R --> DB[(PostgreSQL)]
  P --> F[Private document store]
  P --> J[OCR job queue]
  J --> O[OCR worker]
  O --> DB
  O --> F
  P --> AUD[Audit / outbox]
  AUD --> DB
  L[CTDL and experiment lab] --> K[Core algorithms + synthetic fixtures]
```

Ranh giới đề xuất: Domain (quy tắc độc lập DB), Application (use cases, policy và giao dịch), Infrastructure (EF, SMS, OCR, tệp), Web (UI/API), Tests (unit, relational integration, HTTP/E2E), Lab (không đọc hồ sơ thật). Có thể tách dần từ solution hiện tại, không rewrite đồng loạt. Chưa chốt tên project/API versioning.

## 3. Quy trình nghiệp vụ và quyền

| Tác nhân | Phạm vi quyền dự kiến |
|---|---|
| Thí sinh | Tạo/đọc/sửa bản nháp của mình, nộp phiếu đã xác thực, tải chứng từ, xem yêu cầu bổ sung và lịch sử của mình |
| Cán bộ | Đọc hồ sơ thuộc phạm vi được giao, nhận việc FIFO, OCR/đối chiếu, ghi kết quả và yêu cầu bổ sung; không sửa khai báo thay thí sinh |
| Người phê duyệt | Rà soát các kết quả cần phê duyệt theo quy chế (vai trò đề xuất, cần xác nhận) |
| Quản trị | Quản lý đợt, danh mục, tài khoản, phân quyền; không mặc định được đọc mọi giấy tờ nhạy cảm |
| OCR worker | Chỉ đọc chứng từ của job được cấp quyền; ghi gợi ý, không phê duyệt |
| Kiểm tra viên | Đọc nhật ký theo phạm vi được phép, không chỉnh dữ liệu nghiệp vụ (đề xuất) |

Mọi thao tác kiểm tra quyền ở server dựa vào chủ sở hữu, đợt tuyển sinh, phạm vi phân công và trạng thái; không tin ApplicantId từ client. Tách quyền vận hành và quyền phê duyệt; cần xác nhận danh sách vai trò.

```mermaid
stateDiagram-v2
  [*] --> Draft
  Draft --> Pending: nộp phiên bản đã OTP
  Pending --> InReview: nhận việc
  InReview --> NeedsCorrection: thiếu hoặc sai lệch
  NeedsCorrection --> Pending: nộp lại phiếu hoặc bổ sung chứng từ
  InReview --> Verified: đối chiếu và cán bộ xác nhận
  Verified --> Archived: lưu trữ theo quy trình
  InReview --> Pending: hết lease hoặc trả lại
```

Draft/InReview là trạng thái mới đề xuất, chưa tồn tại trong enum V4.3. Khi nộp lại phiếu tăng revision; chỉ bổ sung chứng từ giữ revision phiếu và tăng phiên bản tập chứng từ. Nộp lại vào cuối FIFO; khóa bản khai đã nộp. Verified nghĩa là đã thẩm định dữ liệu, không có nghĩa trúng tuyển. Hồ sơ chưa đủ điểm cả năm lớp 12 được nhận nhưng không đưa vào xếp hạng mô phỏng. Xếp hạng thực tế cần quy chế, bộ dữ liệu và phê duyệt riêng; không tự động dùng logic top K cũ.

## 4. Hợp đồng API dự kiến (chưa triển khai)

Tất cả yêu cầu xác thực theo tài nguyên, validation server-side, pagination với danh sách và giới hạn kích thước. JSON không trả PII thừa. Lỗi dạng ProblemDetails; 401 chưa đăng nhập, 403 thiếu quyền, 409 xung đột phiên bản/trạng thái, 422 dữ liệu nghiệp vụ không hợp lệ, 429 rate limit.

| Method / route đề xuất | Ý nghĩa |
|---|---|
| POST /api/v1/applications | Tạo bản nháp đợt tuyển sinh |
| PATCH /api/v1/applications/{id}/draft | Sửa nháp, kiểm tra concurrency token |
| POST /api/v1/applications/{id}/otp-challenges | Gửi thử thách tới số đã đăng ký |
| POST /api/v1/otp-challenges/{id}/verify | Xác thực thử thách |
| POST /api/v1/applications/{id}/submit | Nộp đúng revision, OTP một lần; idempotency key |
| POST /api/v1/applications/{id}/documents | Nộp chứng từ, kiểm tra và cách ly |
| GET /api/v1/applications/{id}/progress | Trạng thái và yêu cầu bổ sung |
| POST /api/v1/reviews/claim-next | Nhận hồ sơ đầu hàng trong giao dịch |
| POST /api/v1/reviews/{id}/complete | Ghi kết quả đối chiếu cho đúng phiên bản |
| POST /api/v1/documents/{id}/ocr-jobs | Yêu cầu OCR được cấp quyền |

Đây là danh sách sơ bộ, không phải OpenAPI chính thức; giữ nguyên API hiện có cho đến khi chốt hợp đồng và kế hoạch chuyển đổi. Blazor server có thể gọi application service thay vì HTTP nội bộ.

## 5. Yêu cầu bảo mật và gate triển khai

| Nguy cơ | Biện pháp phải có trước pilot |
|---|---|
| Truy cập trái phép hồ sơ | Chính sách theo tài nguyên, negative tests chéo tài khoản/phân công |
| OTP bị lạm dụng | Secret phía server, thử thách có hạn, rate limit theo tài khoản/số/IP, hash/HMAC có khóa, consume nguyên tử, ràng buộc revision/hash nội dung và mục đích; không hiển thị SMS trong UI |
| Đánh cắp phiên | HTTPS, secure cookie, CSRF, session revoke, MFA cán bộ, quản lý khóa |
| Upload tệp nguy hiểm | Giới hạn kích thước/trang, kiểm tra nội dung và MIME, quarantine/scan, sandbox OCR, timeout, không thực thi macro, private storage, tải xuống có authorize |
| Hai cán bộ xử lý một phiếu | Lease, lock/transaction và concurrency token; stale completion trả 409 |
| Lộ dữ liệu qua log/OCR | Tối thiểu hóa dữ liệu, mã hóa theo threat model, secrets ngoài repo, audit có kiểm soát truy cập, không ghi OTP/raw document vào log |
| Mất dữ liệu | Backup DB và object store nhất quán, diễn tập restore, RPO/RTO do trường xác nhận |
| OCR sai | Hiển thị nguồn/trang/vị trí, trạng thái khớp/sai/chưa rõ, cán bộ xác nhận; không suy ra tính thật giả |

Cần phê duyệt xử lý dữ liệu cá nhân, mục đích và thời hạn lưu, quyền truy cập, quy trình xóa/lưu trữ, nhà cung cấp và hạ tầng trước khi có dữ liệu thật. Không coi demo là hệ thống đã đạt chuẩn pháp lý.

## 6. Kế hoạch chuyển đổi và nghiệm thu

- P0: review thiết kế và quy chế, chọn platform/hạ tầng; test baseline 130/130 phải tiếp tục đạt.
- P1: dựng EF migrations và PostgreSQL thử nghiệm, kiểm tra FK/unique/check, transaction, concurrent submit/claim, rollback.
- P2: thay adapter lưu trữ theo từng use case, Identity/OTP test provider, kho chứng từ riêng; E2E với hai thí sinh và hai cán bộ.
- P3: OCR offline, bộ mẫu được phép/giả lập; đo accuracy theo trường (không tự điền sai), timeout, manual review.
- P4: security review, load test theo số hồ sơ và SLA đã xác nhận, backup/restore, UAT trên môi trường riêng; chỉ pilot khi Học viện cho phép.

Chưa có số hồ sơ/SLA/quy trình cấp quyền, SMS provider, hạ tầng và quy chế được phê duyệt. Những mục này là blocker cho vận hành thật, không phải lý do để đoán quy định.
