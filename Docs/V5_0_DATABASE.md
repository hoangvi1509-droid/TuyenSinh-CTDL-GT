# V5.0 — CSDL quan hệ đề xuất, cập nhật theo V4.8

Trạng thái: mô hình logic chưa có DDL/migration chạy. SQL Server + EF Core đã được chọn cho sandbox V5.1, PostgreSQL là phương án so sánh. Tên bảng/cột dưới đây là hợp đồng thiết kế, không phải schema hiện hành. ID nội bộ UUID đề xuất, thời gian UTC, decimal/numeric cho điểm và NULL là chưa khai/chưa có, không thay bằng 0.

## 1. ERD — chủ thể, phiếu, đợt và xác thực

```mermaid
erDiagram
  CANDIDATE ||--o{ APPLICATION : submits
  ADMISSION_PERIOD ||--o{ APPLICATION : receives
  RULE_VERSION ||--o{ ADMISSION_PERIOD : pins
  ADMISSION_PERIOD ||--o{ PERIOD_OFFER : offers
  MAJOR ||--o{ PERIOD_OFFER : major
  METHOD ||--o{ PERIOD_OFFER : method
  COMBINATION ||--o{ PERIOD_OFFER : combination
  APPLICATION ||--o{ CANDIDATE_GRANT : permits
  CANDIDATE_GRANT ||--o{ CANDIDATE_SESSION : scopes
  APPLICATION ||--o| APPLICATION_DRAFT : edits
  APPLICATION ||--o{ APPLICATION_VERSION : revisions
  APPLICATION_VERSION ||--o{ APPLICATION_CHOICE : selects
  PERIOD_OFFER ||--o{ APPLICATION_CHOICE : available
  APPLICATION ||--o{ OTP_CHALLENGE : verifies
  USER ||--o{ STAFF_PERIOD_ROLE : assigned
  ADMISSION_PERIOD ||--o{ STAFF_PERIOD_ROLE : scopes
  ROLE ||--o{ STAFF_PERIOD_ROLE : permits
```

Candidate là chủ thể dữ liệu, không phải user đăng nhập. Một candidate có thể có hồ sơ ở nhiều đợt; xác định danh tính/ghép candidate chỉ khi quy tắc được duyệt; số điện thoại không phải khóa định danh. Hồ sơ shell được tạo trước lúc submit, current_revision=NULL, không được tính như đã nộp. Access grant thuộc một hồ sơ, revoke/rotate và invalidation phiên; không hồi sinh mã từ applicant public code.

## 2. ERD — học bạ, chứng từ và thẩm định

```mermaid
erDiagram
  APPLICATION_VERSION ||--o{ ACADEMIC_YEAR : declares
  SCHOOL ||--o{ ACADEMIC_YEAR : attended
  ACADEMIC_YEAR ||--o{ ACADEMIC_SCORE : contains
  SUBJECT ||--o{ ACADEMIC_SCORE : identifies
  APPLICATION_VERSION ||--o{ PRIORITY_CLAIM : declares
  PRIORITY_CATEGORY ||--o{ PRIORITY_CLAIM : classifies
  APPLICATION_VERSION ||--o{ CERTIFICATE : declares
  APPLICATION ||--o{ DOCUMENT : owns
  DOCUMENT ||--o{ DOCUMENT_VERSION : revisions
  DOCUMENT_VERSION ||--o{ OCR_JOB : processed
  OCR_JOB ||--o{ OCR_FIELD : extracts
  APPLICATION_VERSION ||--o{ EVIDENCE_SET : snapshots
  EVIDENCE_SET ||--o{ EVIDENCE_MEMBER : lists
  DOCUMENT_VERSION ||--o{ EVIDENCE_MEMBER : selected
  ADMISSION_PERIOD ||--|| QUEUE_CONTROL : serializes
  ADMISSION_PERIOD ||--o{ REVIEW_QUEUE : queues
  EVIDENCE_SET ||--o{ REVIEW_QUEUE : referenced
  REVIEW_QUEUE ||--o{ REVIEW_SESSION : claims
  USER ||--o{ REVIEW_SESSION : officer
  REVIEW_SESSION ||--o{ VERIFICATION_ITEM : compares
  REVIEW_SESSION ||--o{ SUPPLEMENT_REQUEST : requests
  SUPPLEMENT_REQUEST ||--o{ SUPPLEMENT_ITEM : details
  REVIEW_SESSION ||--o{ APPROVAL_ACTION : optional
  APPLICATION ||--o{ AUDIT_EVENT : traces
  APPLICATION ||--o{ LEGACY_HISTORY : preserves
```

APPROVAL_ACTION chỉ là phần mở rộng đề xuất, chưa dùng để cấp quyền hay thay enum. LEGACY_HISTORY bảo toàn sự kiện cũ thiếu revision/evidence snapshot; không tạo phiếu giả. Tách hai sơ đồ để đọc dễ; APPLICATION_VERSION, USER, ADMISSION_PERIOD là thực thể chung.

## 3. Từ điển dữ liệu mức logic

PK = khóa chính; FK = khóa ngoại; UQ = unique; các FK ghép phải chứa khóa cha cùng scope. Không tạo index plaintext CCCD; nếu được phép xử lý định danh, đề xuất lookup HMAC có khóa và mã hóa dữ liệu, có thiết kế quản lý khóa riêng. Điều khoản định danh và duplicate phải duyệt.

| Bảng | PK/FK và trường chính | Bất biến |
|---|---|---|
| identity_users / roles | user_id, role_id (Identity cán bộ) | Không mật khẩu demo/OTP thí sinh trong Identity |
| staff_period_roles | user_id + period_id + role_id PK/FK, valid_until, revoked_at | Phạm vi theo đợt; kiểm tra khi thực hiện, revoke có hiệu lực |
| candidates | candidate_id PK, identity_lookup nullable, identity_ciphertext nullable, verification_state | Không tự công nhận định danh; không UQ phone; UQ lookup chỉ khi chính sách chốt |
| rule_versions | rule_version_id PK, code, version, approved_at, reference | UQ(code,version); version đã dùng không sửa |
| admission_periods | period_id PK, code, opens_at, closes_at, timezone, state, rule_version_id FK | UQ code; closes>opens; quy tắc đóng/mở xem workflow |
| majors / methods / combinations | PK, code, label, active | UQ code; danh mục không xóa nếu đã được tham chiếu |
| period_offers | offer_id PK, period_id FK, major_id/method_id/combination_id FK, quota nullable | UQ tổ hợp scope; quota>=0 hoặc NULL, không suy diễn từ mẫu |
| applications | application_id PK, candidate_id FK, period_id FK, public_code, state, row_version, current_revision nullable | UQ(period_id,public_code); FK (application_id,current_revision) tự phiên bản; số hồ sơ/nguyện vọng theo quyết định D03 |
| candidate_grants | grant_id PK, application_id FK, receipt_digest, bound_contact, created_at, expires_at, revoked_at | UQ digest; tối đa một grant active/hồ sơ theo policy; không receipt rõ |
| candidate_sessions | session_id PK, grant_id FK, session_digest, expires_at, revoked_at | UQ digest; revoke grant làm phiên mất quyền; phiên không cấp quyền hồ sơ khác |
| application_drafts | application_id PK/FK, base_revision nullable, etag, step, saved_at, expires_at, draft_payload | ETag đổi khi lưu; step 1..5; TTL/payload giới hạn; NULL base khi chưa nộp; payload tạm, không chứa OTP/token |
| application_versions | application_id + revision PK, submitted_at, name, birth_date, contact, khai báo mẫu 2026, rule snapshot | revision>=1; immutable sau submit; FK application; thuộc tính form đơn trị, tách bảng con |
| application_choices | application_id + revision + choice_no PK, offer_id FK | choice_no>=1; offer cùng period; số lượng/nguyện vọng chờ duyệt; baseline tối đa một lựa chọn mẫu |
| schools / subjects | PK, code, name | UQ code khi có danh mục; giữ tên/mã khai báo nếu chưa chuẩn hóa |
| academic_years | application_id + revision + grade PK, school_id nullable FK, declared_school/region/province/school_code, reporting_period, per-term results | grade 10..12; FK đúng revision; phân biệt HKI/cả năm, giữ dữ liệu khai báo tại thời điểm nộp |
| academic_scores | application_id + revision + grade + subject_id + term PK, score nullable, qualitative_result nullable | term HK1/HK2/FULL_YEAR/REASSESSMENT; 0..10 hoặc NULL; không đồng thời số và định tính; FK đúng năm |
| priority_categories / priority_claims | category_id PK/code/rule_version; claim_id PK + application_id/revision/category_id FK | UQ type/category trong cùng revision nếu được duyệt; chưa xác nhận quyền hưởng |
| certificates | certificate_id PK, application_id + revision FK, kind, declared_number, score nullable, issued_at nullable | Theo loại, IELTS 0..9 nếu khai; giữ giá trị gốc và lỗi import |
| documents | document_id PK, application_id FK, kind, created_at | nhiều tệp cùng loại; không dùng tên file làm ID |
| document_versions | document_id + version PK, object_key, sha256, mime, bytes, scan_state, uploaded_by | version>=1; bytes>0; UQ object_key; immutable; không public link |
| evidence_sets | evidence_set_id PK, application_id + revision FK, sequence, created_at | UQ(app,rev,sequence); snapshot bất biến khi enqueue |
| evidence_members | evidence_set_id + document_id + document_version PK/FK | cùng application của set; FK ghép hoặc kiểm tra giao dịch |
| ocr_jobs | job_id PK, document_id + version FK, page, engine, model_version, config_digest, status, attempt | page>=1; UQ(doc,version,page,engine,model,config); retry idempotent |
| ocr_fields | field_id PK, job_id FK, field_key, raw_value, normalized_value, confidence, bbox | confidence NULL hoặc [0,1]; giữ nguồn trang/vị trí; không ghi đè bản gốc |
| queue_control | period_id PK/FK, next_sequence, row_version | Một row điều phối/đợt; khóa ngắn trong transaction enqueue/claim/complete |
| review_queue | queue_id PK, period_id/application_id/revision/evidence_set_id FK, sequence, enqueued_at, state | UQ(period_id,sequence); một hàng active/hồ sơ; scope và set đúng revision; queued/held là cùng hàng chưa hoàn tất |
| review_sessions | session_id PK, queue_id FK, period_id FK (cùng queue), reviewer_id FK, staff_session_ref, lease_token_digest, lease_until, state, outcome, completed_at | chỉ một session active mỗi queue **và cả period**; completion kiểm tra chủ giữ, session/tab, snapshot, lease |
| verification_items | item_id PK, session_id FK, field_key, declared_value, evidence_value, source member ref nullable, outcome, note | MATCH/MISMATCH/MISSING/UNREADABLE/NOT_APPLICABLE; ref phải thuộc set; lưu kết quả lịch sử |
| supplement_requests / items | request_id PK + session_id FK, status; item_id PK + request_id/verification_item_id FK, instruction | item thuộc cùng review; không sửa phiếu cũ |
| otp_challenges | challenge_id PK, grant_id/application_id FK, purpose, draft_digest, phone_binding, code_mac, expires_at, attempts, verified_at, consumed_at | không mã rõ; consume một lần cùng submit, binding đúng grant/draft, TTL và throttle |
| approval_actions (tùy chọn) | approval_id PK, review_session_id FK, actor_id FK, outcome, note, decided_at | chỉ dùng nếu được duyệt; cán bộ thẩm định và người duyệt tách biệt khi policy yêu cầu; không tự quyết định trúng tuyển |
| audit_events | event_id PK, period_id FK nullable, application_id FK nullable, actor_id nullable, actor_kind, occurred_at, action, resource_id, outcome, correlation_id | append-only; actor/system/legacy rõ; không token, OTP, raw OCR; quyền đọc theo scope |
| legacy_history | legacy_event_id PK, import_batch_id FK, application_id FK nullable, source_table, source_key, original_revision nullable, original_sequence nullable, payload_minimized, reason | UQ(import_batch_id,source_table,source_key); snapshot thiếu thì ghi rõ; không giả FK đến phiếu chưa tồn tại |
| idempotency_records | scope_id + operation + request_key PK, request_digest, result_ref, expires_at | cùng key khác digest bị từ chối; không lưu secret trong payload | 
| import_batches / import_id_map | batch_id PK, source_digest, status; batch_id + source_kind + source_key PK, target_key | UQ source digest theo nguồn/đợt; replay không tạo duplicate; checksum và báo cáo lỗi |

Các bảng nghiệp vụ hoàn chỉnh thêm created_at, created_by theo cần thiết. Draft payload tạm là ngoại lệ có TTL; dữ liệu phiên bản đã nộp chuẩn hóa. Dữ liệu lịch sử tại thời điểm nộp giữ nhãn khai báo để không thay đổi khi danh mục cập nhật. Chưa duyệt quy chế nên không tự đặt giới hạn chỉ tiêu, số nguyện vọng hoặc phương thức thật.

## 4. Quy tắc SQL/transaction dự kiến

- 1NF: academic_scores một dòng cho một môn/kỳ; 2NF: score phụ thuộc đầy đủ khóa ghép; 3NF: danh mục trường/môn/ngành/rule tách bảng. Historical snapshot và draft payload là ngoại lệ có lý do, không coi JSON là kho nghiệp vụ chính.
- FK scope xuyên bảng: applications.period_id = offer.period_id = queue.period_id; evidence set cùng application/revision; document member cùng application; verification item trỏ member đúng evidence set. Thiết kế composite UNIQUE/FK khi khả thi và giao dịch kiểm tra phần còn lại. Không dùng FK riêng lẻ để vô tình nối chéo scope.
- Index đề xuất: applications(period_id,state), applications(candidate_id,period_id), academic_scores(app,rev,grade), documents(application_id,kind), audit_events(period_id,occurred_at,event_id), review_queue(period_id,state,sequence); đo query plan trước khi tối ưu.
- Một active queue/app, một active review/period. Nếu PostgreSQL được chọn, đề xuất partial unique index theo cột state; nếu SQL Server, kiểm tra cơ chế filtered constraint phù hợp. Không tạo điều kiện index phụ thuộc giờ hiện tại; transaction chuyển expired rõ ràng rồi claim.
- Strict FIFO: khóa queue_control của đúng đợt, lấy MIN sequence chưa hoàn tất (kể cả đang giữ), **không SKIP LOCKED, không vượt hàng**, khóa session/app theo thứ tự cố định. Nếu head đang giữ và lease hợp lệ thì trả conflict. Hết hạn đóng session cũ + log rồi cấp token mới cho chính head trong cùng transaction. Mỗi đợt độc lập, xử lý đồng thời giữa các đợt là đề xuất chờ duyệt.
- Completion: authorize, khóa điều phối → app → queue/session/evidence theo trật tự đã thống nhất, đối chiếu version, snapshot, lease và scope; ghi outcome/verification/supplement, cập nhật state + version, đóng session/queue và audit; commit hoặc rollback toàn bộ. Tương tự submit tiêu thụ OTP, tạo phiên bản, enqueue, xóa nháp trong một transaction; không giữ khóa trong lúc gửi SMS/OCR.
- Document upload không cùng transaction với object store: quarantine, kiểm tra, publish metadata sau khi object đã hoàn tất; retry/outbox, cleanup orphan. Không gắn evidence set vào tệp chưa sẵn sàng.
- Idempotency theo actor/grant, operation, key và request digest; cùng key khác payload → conflict; kết quả completion chỉ một lần. Không dùng secret trong audit.

Mapping SQLite, dữ liệu lịch sử, rollback và acceptance xem [V5_0_MIGRATION_ACCEPTANCE](V5_0_MIGRATION_ACCEPTANCE.md).
