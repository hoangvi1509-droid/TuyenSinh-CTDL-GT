# V5.0 — Kiến trúc và phạm vi nghiệp vụ (RC thiết kế)

**Trạng thái:** đề xuất để nhóm, giảng viên và đơn vị tuyển sinh duyệt; ứng dụng chạy vẫn là V4.8 RC1 (.NET 8). Nối Issue #2, kế thừa PR #3 và PR #8 (commit 99f061bc, CI 162/162, HTTP/SSR và Chromium 390px đạt). Không đổi code, schema, giao diện hoặc dữ liệu. Chỉ dùng fixture giả lập.

## 1. Kiểm kê hiện trạng

| Khả năng đã có | Nguồn code / lưu trữ | Giữ khi chuyển đổi |
|---|---|---|
| Cổng thí sinh không tài khoản | AuthPages, DemoAccounts, CandidateWorkspace; candidate_access | Phiên phạm vi đúng một hồ sơ, mã bí mật không nằm trong URL; mã công khai không cấp quyền |
| Nháp 5 bước, ETag, TTL | CandidateDrafts; candidate_drafts | Nháp chưa nộp không vào hàng chờ; chống ghi đè; khi submit xóa nháp nguyên tử; không giữ OTP |
| Hồ sơ/đăng ký, điểm HKI/cả năm | Models, Registration, Exam2026; workspace snapshot | Phiếu thiếu điểm chưa được xếp hạng mẫu; nộp lại tăng revision, bổ sung chứng từ không tăng revision |
| Chứng từ và OCR | SqliteWorkspaceStore, LocalOcrService | BLOB, từng trang; chỉ hỗ trợ đối chiếu, không xác minh tính thật giả |
| FIFO và thẩm định | AdmissionWorkspace, Structures, StaffReviewWorkflow | Một hồ sơ đầu hàng tại một thời điểm, lease 5 phút theo phiên/tab; nhận/nhả/gia hạn, audit và kết quả nguyên tử |
| CTDL&GT và phòng thực nghiệm | Algorithms/Structures/LearningLab/ExperimentLab | Không thay thuật toán bằng SQL; chỉ dùng fixture mô phỏng, không đọc dữ liệu thật |

Chưa có nhiều đợt chạy thật, phân quyền theo đợt, SMS thật, quy trình cấp lại mã thất lạc, migration quan hệ hoặc phê duyệt chính thức. SQLite version toàn kho hiện có gây xung đột cả khi cập nhật hồ sơ khác; V5.1 đề xuất version theo tài nguyên, không giảm bảo vệ FIFO. Không coi OTP demo là xác minh danh tính thật.

## 2. ADR-001 — Modular monolith (đề xuất)

Một ứng dụng ASP.NET Core/Blazor, chia module logic, không cần rewrite hoặc microservices ở giai đoạn này. UI V5 của nhóm giữ nguyên; adapter nghiệp vụ thay dần sau kiểm thử parity. SQL Server + EF Core đã được chọn cho sandbox V5.1 (xem [D01](V5_0_DECISIONS.md)); hạ tầng pilot chưa chốt. ASP.NET Core Identity cho cán bộ/điều hành là đề xuất; **không bắt buộc tài khoản thí sinh**. Mã tra cứu/phiên và OTP đi qua adapter riêng. Lựa chọn runtime và provider trước pilot, chưa cài package.

```mermaid
flowchart TB
  C[Thí sinh: mã tra cứu] --> W[Web Blazor]
  S[Cán bộ / quản trị] --> W
  W --> P[Application services và policy theo tài nguyên]
  P --> D[Domain: hồ sơ, đợt, FIFO, workflow]
  P --> I[Adapter receipt/session và Identity cán bộ]
  P --> O[Adapter OTP]
  P --> R[Repository và Unit of Work]
  R --> DB[(CSDL quan hệ)]
  P --> F[Kho chứng từ riêng]
  P --> J[OCR jobs]
  J --> K[OCR worker cô lập]
  K --> F
  K --> DB
  P --> A[Audit và outbox]
  A --> DB
  L[Phòng học CTDL và thực nghiệm] --> T[Core algorithms và fixture giả lập]
```

| Biên module | Trách nhiệm | Không làm |
|---|---|---|
| Identity/access | Grant hồ sơ, phiên, OTP, scope theo đợt, quyền tác vụ | Không tự kết luận đủ điều kiện |
| Admissions | Đợt, danh mục, hồ sơ, draft, phiên bản, điểm | Không lưu secret/OCR raw trong log |
| Evidence | Chứng từ, version, evidence set, OCR job | Không tự công nhận chứng từ |
| Review | FIFO, lease, thẩm định, yêu cầu bổ sung | Không thay nội dung thí sinh; không bỏ đầu FIFO |
| Decision (tùy chọn sau duyệt) | Hồ sơ đề nghị, người phê duyệt theo chính sách | Không coi Verified là trúng tuyển |
| Audit/report | Audit bất biến, báo cáo tổng hợp có scope | Không trả PII thừa |
| Lab | CTDL tự cài đặt, demo, benchmark | Không kết nối dữ liệu thực |

Repository không mở trực tiếp cả kho với browser; application service điều phối giao dịch và trả projection. Domain không phụ thuộc EF/SQL; interface cụ thể, DI và migration ở V5.1.

## 3. State machine và quy trình

```mermaid
stateDiagram-v2
  [*] --> Draft
  Draft --> Pending: OTP + nộp phiên bản
  Pending --> Held: nhận đầu FIFO
  Held --> Pending: nhả hoặc hết hạn
  Held --> NeedsCorrection: ghi thiếu hoặc sai
  Held --> Verified: ghi kết quả khớp
  NeedsCorrection --> Pending: sửa phiếu hoặc bổ sung chứng từ
  Verified --> Archived: lưu trữ có quyền
```

Draft là hồ sơ chưa nộp (current_revision NULL); Held là **trạng thái phân công dẫn xuất**, không thay FileStatus.Pending. Đây là sơ đồ happy path đề xuất; luồng archive/reopen khác phải duyệt, V4.8 vẫn giữ logic cũ. Chỉ correction được sửa phiếu; bổ sung chứng từ giữ revision, tạo evidence set mới, xếp cuối FIFO. Thẩm định hoàn tất cần token giữ, scope đợt, phiên, revision, evidence set, row version còn hợp lệ. Kết quả và nhật ký giao dịch cùng commit. Verified chỉ phản ánh đối chiếu; không có quyết định trúng tuyển. Nghiệp vụ chi tiết xem [Use cases](V5_0_WORKFLOW.md).

## 4. Hợp đồng dịch vụ/API dự kiến (chưa triển khai)

Có thể gọi trực tiếp application service từ Blazor; route chỉ mô tả hợp đồng. Tất cả POST/PATCH/DELETE kiểm tra CSRF khi dùng cookie, quyền trên server, trạng thái và dữ liệu; danh sách có pagination, lỗi không lộ dữ liệu trái quyền. Dùng token version cho cập nhật, idempotency key theo phạm vi tác vụ với submit/complete. 401 chưa có phiên, 403/404 theo chính sách không tiết lộ sự tồn tại, 409 stale/lifecycle, 422 validation, 429 rate limit.

| Tác vụ | Route đề xuất | Điều kiện |
|---|---|---|
| Mở hồ sơ mới | POST /api/v1/candidate/start | Đợt mở/được phép; cấp grant + mã ngẫu nhiên một lần |
| Mở lại hồ sơ | POST /api/v1/candidate/access | Mã bí mật, lỗi chung, phiên theo hồ sơ |
| Dữ liệu nháp | GET/PUT/DELETE /api/v1/candidate/draft | Giới hạn payload, ETag/base revision; TTL, chủ thể đúng grant |
| Xác thực nộp | POST /api/v1/candidate/otp-challenges; POST /api/v1/candidate/otp-challenges/{id}/verify | Digest phiếu và điện thoại đã ràng buộc, không trả mã trên UI thật |
| Nộp phiếu | POST /api/v1/candidate/submit | Đợt hợp lệ, OTP verified chưa consume, tag/version |
| Chứng từ | POST /api/v1/candidate/documents | Scope, kiểm tra tệp, version, evidence set |
| Tiến độ | GET /api/v1/candidate/progress | Projection đúng hồ sơ, không trả nhật ký nội bộ |
| Nộp bổ sung | POST /api/v1/candidate/supplement | Đang NeedsCorrection, phiên bản/tập chứng từ đúng |
| Nhận việc | POST /api/v1/periods/{id}/reviews/claim-next | Cán bộ có scope, chỉ đầu FIFO |
| Gia hạn/nhả | POST /api/v1/reviews/{id}/renew hoặc /release | Chủ giữ + session/tab secret, chưa hết hạn |
| Ghi kết quả | POST /api/v1/reviews/{id}/complete | Chủ giữ, phiên bản/set đúng, commit nguyên tử |
| OCR job | POST /api/v1/documents/{id}/ocr-jobs | Cán bộ có quyền, đúng tài nguyên |
| Danh mục/đợt | POST/PATCH /api/v1/periods/... | Quản trị được cấp quyền; audit, rule version bất biến |

Không nhận applicant ID từ browser thí sinh để chọn chủ thể. Không cấp token giữ qua URL hoặc log. Không khôi phục token phiên cũ sau migration.

## 5. Các điều kiện an toàn trước pilot

Đây là yêu cầu thiết kế cần thẩm định, chưa phải kiểm chứng bảo mật hay kết luận tuân thủ.
| Nguy cơ | Kiểm soát dự kiến / gate |
|---|---|
| Lộ mã tra cứu, mất mã | Mã ngẫu nhiên, lưu digest, no-store, giới hạn thử; quy trình xác minh cấp lại/thu hồi được duyệt, không dùng mã công khai hoặc số điện thoại để cấp quyền |
| OTP bị lạm dụng | Nhà cung cấp được duyệt, secret phía server, hết hạn, giới hạn thử/gửi theo scope, chỉ lưu MAC, consume đúng draft digest một lần trong giao dịch |
| Quyền vượt phạm vi | Policy server theo grant/đợt/phân công/tác vụ; default deny; test quyền sau revoke; không mặc định admin được xem chứng từ |
| Phiên bị chiếm | HTTPS, secure cookie, CSRF, session revoke/MFA cán bộ; quản lý khóa và không dùng mật khẩu demo |
| Upload/OCR | Giới hạn loại/kích thước/trang, cách ly, kiểm tra tệp, OCR sandbox/timeouts, kho riêng, không tự kết luận thật giả |
| Đồng thời | Version tài nguyên, lock hàng điều phối FIFO, lease bound session/tab, retry giới hạn; không fallback ghi không khóa |
| Lộ qua audit | Tối thiểu hóa, mã hóa và quyền theo scope; không log raw OCR, mã bí mật, OTP hoặc ảnh giấy tờ |
| Mất dữ liệu | Backup DB/object store, checksum, thử restore/rollback; RPO/RTO do trường xác nhận |

## 6. Lộ trình và giới hạn

- V5.0: đối chiếu nghiệp vụ, ERD, policy, migration plan, acceptance gate và phân công. CI baseline chỉ kiểm tra không hồi quy.
- V5.1: SQL Server relational sandbox độc lập sau chọn DBMS; schema nghiệp vụ đầy đủ vẫn chờ duyệt, migrations và integration test; parity trước cutover. Không thay kho SQLite nguồn.
- V5.2: phòng học SQL trên dữ liệu tổng hợp; V5.3: scope/identity và hardening; V5.4: báo cáo/đợt, thử tải/UAT; V6.0 chỉ khi được Học viện phê duyệt.

Chưa có phê duyệt biểu mẫu, hạ tầng, chính sách xét tuyển, xử lý dữ liệu, quy mô tải và SLA; không tự suy diễn. Xem [Database](V5_0_DATABASE.md), [Workflow và quyền](V5_0_WORKFLOW.md), [Migration & nghiệm thu](V5_0_MIGRATION_ACCEPTANCE.md), [Decision register](V5_0_DECISIONS.md).
