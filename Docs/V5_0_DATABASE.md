# V5.0 — Mô hình CSDL quan hệ đề xuất

Trạng thái: ERD và từ điển mức logic, chưa có DDL/migration chạy. PostgreSQL + EF Core là đề xuất. Baseline hiện tại dùng workspace snapshot JSON, documents BLOB và ocr_results; giữ nguyên kho cũ. Mỗi ID nghiệp vụ dùng UUID đề xuất; thời gian UTC (timestamptz); điểm numeric chính xác, NULL nghĩa là chưa có, không thay bằng 0.

## ERD lõi

```mermaid
erDiagram
  USER ||--o| CANDIDATE : owns
  CANDIDATE ||--o{ APPLICATION : submits
  ADMISSION_PERIOD ||--o{ APPLICATION : receives
  APPLICATION ||--o{ APPLICATION_VERSION : revisions
  APPLICATION_VERSION ||--o{ ACADEMIC_YEAR : declares
  SCHOOL ||--o{ ACADEMIC_YEAR : attended
  ACADEMIC_YEAR ||--o{ ACADEMIC_SCORE : contains
  SUBJECT ||--o{ ACADEMIC_SCORE : identifies
  APPLICATION_VERSION ||--o{ PRIORITY_CLAIM : declares
  PRIORITY_CATEGORY ||--o{ PRIORITY_CLAIM : classifies
  APPLICATION_VERSION ||--o{ CERTIFICATE : declares
  APPLICATION_VERSION ||--o{ EVIDENCE_SET : snapshots
  EVIDENCE_SET ||--o{ EVIDENCE_MEMBER : lists
  APPLICATION ||--o{ DOCUMENT : owns
  DOCUMENT ||--o{ DOCUMENT_VERSION : revisions
  DOCUMENT_VERSION ||--o{ EVIDENCE_MEMBER : selected
  DOCUMENT_VERSION ||--o{ OCR_JOB : processed
  OCR_JOB ||--o{ OCR_FIELD : extracts
  APPLICATION ||--o{ REVIEW_QUEUE : queues
  REVIEW_QUEUE ||--o{ REVIEW_SESSION : claims
  EVIDENCE_SET ||--o{ REVIEW_SESSION : reviewed
  REVIEW_SESSION ||--o{ VERIFICATION_ITEM : compares
  REVIEW_SESSION ||--o{ SUPPLEMENT_REQUEST : requests
  SUPPLEMENT_REQUEST ||--o{ SUPPLEMENT_ITEM : details
  APPLICATION ||--o{ OTP_CHALLENGE : verifies
  APPLICATION ||--o{ AUDIT_EVENT : traces
```

## Từ điển dữ liệu mức logic

PK = khóa chính; FK = khóa ngoại; UQ = unique. Các trường audit created_at/created_by thêm theo nhu cầu. Không lưu CCCD rõ trong log/index; định danh đã chuẩn hóa dùng blind index/HMAC có khóa và bản mã nếu trường phê duyệt. Không áp đặt duy nhất số điện thoại. Phạm vi chống trùng hồ sơ theo đợt, cần xác nhận nghiệp vụ.

| Bảng | Khóa và thuộc tính chính | Ràng buộc đề xuất |
|---|---|---|
| identity_users / roles / user_roles | Identity quản lý user_id, role_id | UQ tên tài khoản chuẩn hóa; không lưu mật khẩu rõ |
| candidates | candidate_id PK, user_id FK, identity_lookup, identity_ciphertext, contact | UQ user_id; identity_lookup UQ nếu policy chốt định danh duy nhất |
| admission_periods | period_id PK, code, start_at, end_at, rule_version | UQ code; end > start |
| applications | application_id PK, candidate_id FK, period_id FK, public_code, status, row_version, current_revision | UQ (candidate_id,period_id), UQ (period_id,public_code) đề xuất; current_revision trỏ đúng phiếu |
| application_versions | application_id + revision PK, submitted_at, name, birth_date, các trường khai báo theo mẫu 25 mục | revision >=1; immutable sau submit; giữ dữ liệu đã khai tại thời điểm nộp |
| schools | school_id PK, code, name | UQ code khi có danh mục chính thức |
| subjects | subject_id PK, code, name | UQ code |
| academic_years | application_id, revision, grade PK ghép; school_id FK, year, learning_result, conduct_result | FK đúng phiên bản; grade 10..12 |
| academic_scores | application_id, revision, grade, subject_id, term PK ghép; score, qualitative_result | term HK1/HK2/FULL_YEAR; numeric 0..10 hoặc NULL; không trộn định tính/định lượng; FK đúng năm |
| priority_categories | category_id PK, code, rule_version | UQ (code,rule_version) |
| priority_claims | claim_id PK, application_id + revision FK, category_id FK | UQ theo loại trong phiên bản; chưa xác nhận quyền hưởng |
| certificates | certificate_id PK, application_id + revision FK, kind, declared_number, score, issued_at | Điều kiện theo loại, IELTS 0..9 nếu khai; không tự xác minh pháp lý |
| documents | document_id PK, application_id FK, kind | Cho phép nhiều tệp cùng loại (nhiều trang/chứng từ) |
| document_versions | document_id + version PK, object_key, sha256, mime, bytes, scan_status, uploaded_by | version>=1; bytes>0; UQ object_key; bất biến; không public URL |
| evidence_sets | evidence_set_id PK, application_id + revision FK, sequence, created_at | UQ (application_id,revision,sequence); immutable khi dùng thẩm định |
| evidence_members | evidence_set_id + document_id + document_version PK/FK | cùng application với evidence_set; composite FK hoặc constraint/transaction kiểm tra |
| ocr_jobs | job_id PK, document_id + version FK, page, engine, model_version, status, attempt, created_at | page>=1 và giới hạn theo cấu hình; idempotency theo nội dung/engine/cấu hình |
| ocr_fields | field_id PK, job_id FK, field_key, raw_value, normalized_value, confidence, bbox, page | confidence NULL hoặc trong [0,1]; không ghi đè chứng từ gốc |
| review_queue | queue_id PK, application_id + revision FK, evidence_set_id FK, enqueued_at, sequence, status | unique active row per application; index (status,sequence); sequence tăng; ràng buộc set cùng revision |
| review_sessions | session_id PK, queue_id FK, evidence_set_id FK, reviewer_id FK, lease_until, status, outcome, reviewed_at | chỉ một session active mỗi queue; completion kiểm tra lease/version hiện hành |
| verification_items | item_id PK, session_id FK, field_key, declared_value, evidence_value, source OCR/document ref, outcome, reviewer_note | outcome MATCH/MISMATCH/UNREADABLE/MISSING/NOT_APPLICABLE; evidence ref đúng set; lưu bản chụp kết quả |
| supplement_requests | request_id PK, session_id FK, status, created_at | giữ lịch sử, không thay phiếu cũ |
| supplement_items | item_id PK, request_id FK, verification_item_id FK, instruction | reference item cùng review session |
| otp_challenges | challenge_id PK, user_id FK, application_id FK, purpose, revision_or_digest, phone_binding, code_mac, expires_at, attempts, consumed_at | không lưu mã rõ; consume một lần, rate limit/resend theo policy |
| audit_events | event_id PK, actor_id (nullable service), application_id nullable FK, occurred_at, action, resource_id, outcome, correlation_id | append-only; không chứa OTP, raw OCR hoặc bản scan; kiểm soát truy cập/retention |

Các danh mục ngành, phương thức, tổ hợp, nguyện vọng, chỉ tiêu, quy tắc và thông báo/outbox cần ERD bổ sung sau khi có quy chế. Không chạy xếp hạng tuyển sinh thật bằng trường Group/Score1..3 giả lập. Vai trò cụ thể và trường dữ liệu bắt buộc cần chủ nghiệp vụ xác nhận.

## Chuẩn hóa và bất biến

- 1NF: một môn, một kỳ, một giá trị trên mỗi dòng academic_scores; không nhét danh sách điểm vào chuỗi.
- 2NF: thuộc tính điểm phụ thuộc đầy đủ (phiếu, revision, lớp, môn, kỳ); tên môn nằm ở subjects.
- 3NF: trường THPT, mã danh mục và quy tắc ưu tiên ở bảng riêng; không cập nhật tên danh mục qua mọi dòng điểm. Dữ liệu khai báo/historical snapshot là sự kiện lịch sử có chủ đích, giữ nguyên nếu danh mục đổi.
- FK ghép đảm bảo điểm và evidence thuộc đúng revision, chứng từ thuộc đúng application, kết quả review tham chiếu tập chứng từ bất biến. Khi thiết kế DDL phải enforce ở DB nơi khả thi và service trong giao dịch, không chỉ UI.
- Unique partial indexes bảo đảm mỗi hồ sơ chỉ có một hàng chờ active và mỗi hàng chỉ một phiên thẩm định active. Index (period_id,status), (candidate_id,period_id), (application_id,revision), (status,sequence), (application_id,occurred_at,event_id) phục vụ danh sách và tra cứu audit; đo EXPLAIN trước khi thêm index.
- Mọi thay đổi trạng thái, version, queue, kết quả và audit trong cùng transaction. Không cập nhật phiếu nộp tại chỗ. Khóa hàng hồ sơ trước khi consume OTP + submit. Token optimistic concurrency trên hồ sơ; retry có giới hạn khi serialization failure, không ghi đè.
- FIFO: lấy hàng đầu bằng khóa hàng trong transaction ngắn; nếu strict FIFO không dùng SKIP LOCKED để vượt hàng chưa claim; sau claim có thể xử lý song song với lease. Chính sách ưu tiên khác cần phê duyệt và ghi audit.
- Review completion kiểm tra revision và evidence_set chưa bị thay thế, lease còn hiệu lực; nếu stale, từ chối và giữ lịch sử. Không sửa kết quả cũ.
- DB và object store không cùng transaction: quarantine upload, xác minh, publish metadata sau khi object hoàn tất; retry/idempotency và job dọn orphan theo retention đã duyệt.

## Kế hoạch migration thử nghiệm

1. Sao lưu SQLite và checksum trong môi trường riêng; đọc-only bản nguồn. Chỉ fixture giả lập. Không nhập user/password demo vào Identity thật.
2. Parse workspace bằng AdmissionWorkspace.Restore (bất biến baseline), tách applicant/revision, academic years/scores, review/audit/queue; lập bảng mapping ID. Cột chưa có dữ liệu để NULL hoặc báo cần xem xét, không suy diễn.
3. Bản cũ chỉ giữ phiếu hiện hành, không đủ dữ liệu dựng lại mọi version đã nộp: giữ lịch sử thẩm định nguồn và đánh dấu thiếu snapshot, không tạo bản khai lịch sử giả. Thiếu trường căn cước/đợt/rule đánh dấu demo, không cấp tư cách hợp lệ.
4. Chuyển BLOB sang object store thử nghiệm; đối chiếu checksum/kích thước, mapping OCR theo trang. Không gắn nhầm review vào chứng từ không chứng minh được nguồn.
5. So sánh số lượng hồ sơ/trạng thái, FIFO, điểm theo lớp/kỳ, số lần review, audit, documents và OCR; báo các dòng không chuyển được; import idempotent. Không cắt chuyển nếu mismatch.
6. Thử rollback, restore và chạy test baseline; chỉ chuyển traffic khi phê duyệt riêng. V5.0 chưa có migration executable.
