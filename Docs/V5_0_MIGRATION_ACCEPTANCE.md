# V5.0 — Kế hoạch migration, kiểm thử và nghiệm thu

Không có migration executable ở V5.0. Mục tiêu: V5.1 thử trên kho quan hệ **riêng**, chỉ dữ liệu tổng hợp. Nguồn tham chiếu chạy thật của demo: V4.8 commit 99f061bc, CI [50294384535](https://github.com/hoangvi1509-droid/TuyenSinh-CTDL-GT/actions/runs/50294384535), 162/162 MSTest, build 0 warning/0 error, HTTP/SSR + Chromium 390px hai cán bộ đạt. Manual Blazor/OCR/UAT chưa nghiệm thu toàn diện.

## 1. Nguồn → đích và chính sách chuyển

| Nguồn V4.8 | Đích | Quy tắc không suy diễn |
|---|---|---|
| workspace.version + snapshot | import_batches + import_id_map + applications | Đọc bằng AdmissionWorkspace.Restore và CheckInvariant; source checksum/version, map UUID ổn định; một đợt IMPORT-DEMO do fixture, không gán đợt thật |
| Applicants.Id/Name/Group/Score1..3/Status/Revision | candidate + application + version hiện có | Giữ mã nguồn và trạng thái/mã nhóm mô phỏng; Score1..3 không tự chuyển thành điểm chính thức. Với thiếu Registration, đánh dấu legacy |
| RegistrationDetails | application_versions | BirthDate/School/Phone/Priority; nếu thiếu Form2026 không bịa trường |
| Exam2026: BoardCode/CandidateType/Sex/Height/Weight/Birthplace/Ethnicity/Identity/Residence/ProvinceCode/CommuneCode/Service*/T11* | version và nhóm thuộc tính khai báo | Giữ giá trị khai báo/bản gốc khi cần đối chiếu; không tự chuẩn hóa mã thiếu danh mục; không ghi PII vào báo cáo/log |
| Exam2026: GraduationYear/ExamNumber/PriorityRegion/ForeignLanguage/Awards/LanguageCertificate/IeltsBand/OtherCertificate/ContactAddress/Declaration | version, priority_claims, certificates | Khai báo không phải xác nhận; giữ NULL cho chưa có; không tạo certificate chứng nhận từ lời khai |
| Exam2026: Method/Academy/AcademyCode/Major/MajorCode/ExamCode/Combination | application_choices và catalog demo | Tạo mapping demo duy nhất; mã/nhãn chưa được xác nhận, không tạo chỉ tiêu từ Top K |
| SchoolYear[0..2]: School/Region/ProvinceCode/SchoolCode/Period/Academic/Conduct/Term1Academic/Term1Conduct | academic_years grade 10/11/12 | preserve reporting_period HKI/cả năm; mã trường chưa xác nhận giữ declared_school, FK nullable |
| Marks/Term1Marks/Term2Marks/ReassessmentMarks (10 vị trí; decimal?) | academic_scores | Map vị trí môn theo Exam2026/AcademicGrid hiện hành, FULL_YEAR/HK1/HK2/REASSESSMENT; NULL không đổi thành 0; không tự tính điểm cả năm |
| Pending[] | review_queue + queue_control | Giữ thứ tự mảng, sequence 1..n theo đợt demo, next_sequence=n+1; chỉ Pending một lần, không sort lại theo điểm/mã |
| ReviewRounds + Evidence/Check hiện hành | review_sessions/verification_items nếu đủ quan hệ; legacy_history nếu thiếu | Lịch sử revision cũ không có full snapshot; không tạo phiếu giả hoặc gắn review vào tài liệu đoán; preserve source sequence, timestamp, outcome, note đã giảm dữ liệu |
| Audit[] | audit_events hoặc legacy_history | source Sequence giữ thứ tự, actor không có thì legacy/unknown; không gán người thực hiện từ suy đoán |
| candidate_access | application shells, mapping grant thử nghiệm | Có thể có mã WEB- chưa submit; shell current_revision=NULL. Không mang hash receipt/token phiên/mật khẩu demo vào môi trường khác; tạo grant giả lập mới theo quy trình thử nghiệm, báo số grant cần cấp lại |
| candidate_drafts | application_drafts | Chỉ dữ liệu fixture, TTL và base revision hợp lệ; ghi nhận skipped expired/stale. Tạo ETag mới, không lưu OTP hay token. Nếu shell không map được, đưa vào quarantine báo cáo |
| documents (BLOB) | documents + document_versions | Preserve source ID/revision/kind/mime, checksum byte-for-byte, kích thước, nguồn upload; nếu revision snapshot thiếu ghi legacy association, không tạo version giả |
| ocr_results | ocr_jobs + ocr_fields hoặc legacy_history | Đúng document/page; legacy engine/TSV chưa chắc có version nên đánh dấu unknown; giữ nội dung cần thiết trong kho riêng, không log raw |
| review_hold | không khôi phục active lease | Đóng quyền giữ trước export hoặc chờ hết hạn trong nguồn demo, giữ nguyên thứ tự pending; không chuyển token/session; checkout mới phải nhận lại |
| review_activity | audit_events | Preserve sequence/actor/action/revision/time; không lưu token, actor demo đánh dấu source; lịch sử không có FK đủ thì legacy_history |

Không nhập dữ liệu cá nhân thật, không viết fixture lên kho thường, không trích secret vào báo cáo. Danh mục môn/biểu mẫu cụ thể phải đối chiếu code và được duyệt trước mapping executable.

## 2. Trình tự thực hiện V5.1 (sau phê duyệt)

1. **Inventory và preflight:** chốt schema_version, checksum snapshot/BLOB, integrity check nguồn, kiểm tra có dữ liệu thực hay không; nếu có dừng. Khóa quá trình ghi/chờ nhả lease trong lần trích xuất thử; ghi version và số hàng. Backup SQLite nhất quán trên bản copy (không chỉ copy file đang ghi). Đặt nguồn read-only; giữ bản gốc và checksum.
2. **Dựng sandbox quan hệ:** DB/profile riêng, migrations có version và schema mới, không trỏ tên/đường dẫn production; chạy migrate up/down trên fixture sạch, validate PK/FK/check/unique.
3. **Dry run:** deterministic mapping, chuẩn hóa theo bảng trên; các trường thiếu/quy tắc chưa chốt đưa vào báo cáo quarantine, không bỏ dòng im lặng. Không kết nối file nguồn ngoài phạm vi sandbox.
4. **Import:** dùng import batch/IDs, transaction cho phần quan hệ; object store dùng checksum và idempotency. Lưu audit import không chứa PII, đối chiếu trước khi publish. Import lần hai cùng batch/digest không nhân bản; batch lỗi không được coi là đã import.
5. **Reconcile:** dưới đây là tiêu chí bắt buộc; bất kỳ sai lệch không giải thích/approve ⇒ dừng, không cutover. Grant/lease cũ cố ý không replay, ghi riêng lý do và expected counts.
6. **Parity:** chạy hồi quy 162 test baseline không sửa bớt, integration relational test và E2E; so sánh projection của fixture ở hai adapter; đo SQL query plan, số query, lock/race.
7. **Rollback/restore:** diễn tập xóa đích sandbox hoặc restore snapshot đích + object store tương ứng; đối chiếu checksum lại nguồn read-only. Trước cutover thật cần phương án rollback có window, khóa ghi & xử lý delta, phê duyệt RPO/RTO; V5.1 chưa chuyển traffic.

## 3. Bảng đối chiếu bắt buộc

| Chỉ số | Điều kiện pass |
|---|---|
| Số hồ sơ đã nộp theo trạng thái, revision hiện hành | Khớp 1-1 theo mapping, không tính shell/nháp là đã nộp |
| Shell, nháp active/expired/stale | Đủ accounted = imported + explicitly skipped/quarantined; không có ETag/secret cũ |
| Queue | Số lượng và thứ tự ID khớp từng vị trí; đúng một row active/Pending; next_sequence đúng |
| AcademicScore | Giá trị theo đủ 4 loại kỳ, lớp, môn khớp; missing/null giữ nguyên |
| ReviewRound và audit | Số round/event và sequence/time/outcome đối chiếu; số legacy thiếu snapshot báo riêng, không giả tạo |
| Documents/OCR | Count, byte length, SHA-256 file, page, mapping đúng; lỗi/quarantine có lý do |
| Quyền và lease | 0 secret/lease/session cũ được nhập, grant cũ không mở hồ sơ mới, cấp mã fixture mới đúng chủ thể |
| Bất biến | 0 orphan FK, 0 duplicate active/sequence, 0 liên kết chéo đợt, so sánh round-trip projection không lệch |
| Replay | Chạy lại cùng input không tăng hồ sơ/queue/review/doc; rollback phục hồi trạng thái và checksum nguồn không đổi |

Báo cáo mỗi batch: hash nguồn, schema version, timestamp UTC, version code, số dòng nguồn/đích/skip/quarantine theo bảng, mismatch từng loại, expected delta, người duyệt. Không dùng tên/CCCD/mã tra cứu trong CI artifact. Chỉ pass nếu mọi delta được giải thích và duyệt; không biến unmatched thành success.

## 4. Ma trận kiểm thử

| ID | Phạm vi | Ca thử bắt buộc và expected |
|---|---|---|
| R01 | Baseline | 162 MSTest, build, HTTP/SSR, reconnect/theme/checklist hai cán bộ; không giảm test |
| DB01 | PK/FK scope | Tham chiếu offer/revision/evidence/doc/queue khác đợt hoặc khác hồ sơ, insert orphan ⇒ từ chối |
| DB02 | Unique/nullable | Hai active queue cùng app, sequence trùng, hai active session cùng period ⇒ fail; điểm NULL giữ đúng |
| DB03 | Idempotency | Import cùng digest hai lần ⇒ count/checksum không đổi, khác payload với cùng key ⇒ conflict |
| TX01 | Submit | Hai tab cùng ETag/OTP ⇒ đúng một commit; inject lỗi sau consume OTP ⇒ rollback draft/version/queue/audit |
| TX02 | Claim race | Hai cán bộ cùng head, ít nhất một request đồng thời => đúng một lease; head held không SKIP LOCKED |
| TX03 | Completion race | Hai completion, stale token/row version hoặc expiry ⇒ tối đa một outcome; inject lỗi giữa audit và update ⇒ rollback hết |
| TX04 | Bổ sung | Sửa phiếu tăng revision, bổ sung set giữ revision, đưa cuối queue; lịch sử cũ giữ nguyên |
| TX05 | Nhiều đợt | Hai period độc lập, claim song song mỗi period; scope chéo và duplicate theo policy bị từ chối |
| SEC01 | Candidate access | Receipt sai/revoked, grant/ID chéo, session cũ, public code/phone không cấp quyền ⇒ deny; không PII trong lỗi |
| SEC02 | Staff/RBAC | Staff khác period, không hold, admin không quyền đọc mặc định, auditor cố ghi, worker ngoài job ⇒ deny |
| SEC03 | OTP | Sai digest/phone, hết hạn, vượt số lần, reuse, change draft after verification ⇒ không submit |
| SEC04 | Chứng từ | MIME không hợp lệ, quá dung lượng/trang, quarantine chưa ready, cross-doc download, job timeout ⇒ không publish/deny |
| SEC05 | Audit | Không log OTP/receipt/token/raw scan; role không có quyền không đọc; trực tiếp sửa/xóa audit bị từ chối |
| UI01 | Trải nghiệm | 390/768/1440px, light/dark, keyboard, focus checklist, reconnect/refresh draft, hai phiên staff; theme assets không đổi |
| OCR01 | Đối chiếu | Fixture khớp/sai/thiếu/chưa rõ, HKI/cả năm, nguồn trang; cán bộ phải xác nhận; OCR không đánh giá thật giả |
| MIG01 | Reconcile | Đối chiếu toàn bộ bảng mục 3 và thiếu snapshot lịch sử → legacy, không bịa record |
| MIG02 | Restore | Hỏng import một phần, rollback, restore nguồn/đích sandbox/object, checksum trước/sau |
| PERF01 | Tải/SQL | Đo p50/p95, số query/row scan, contention, lỗi; quy mô và ngưỡng pass chờ người dùng nghiệp vụ duyệt, không bịa SLA |
| UAT01 | Nghiệp vụ | Hai thí sinh, hai cán bộ, người quản trị, bộ fixture thiếu/đủ; quy trình chính thức, scope, bảo mật và phê duyệt của đơn vị |

## 5. Gates và trách nhiệm nghiệm thu

| Gate | Đầu ra | Điều kiện chuyển tiếp |
|---|---|---|
| G0 – Baseline | CI trên commit V4.8 + docs | Build/test/HTTP/browser xanh; không thay code UI |
| G1 – Thiết kế | ERD, workflow, quyền, decision register, test plan | Trưởng nhóm/giảng viên duyệt mô hình; chủ nghiệp vụ xác nhận các quyết định ảnh hưởng quy chế; DBMS/provider được chọn |
| G2 – Sandbox | DDL/migrations, relational tests, import dry-run | FK/check/unique, idempotency, tx/rollback, parity; chỉ fixture |
| G3 – Readiness | Security review, E2E/UAT, tải và restore | Scope, mã tra cứu/OTP, retention, SLA và các test bắt buộc đạt; không dữ liệu thật khi thiếu phê duyệt |
| G4 – Pilot | Phương án hạ tầng, quyền vận hành, cutover/rollback, sự chấp thuận | Đơn vị/Học viện phê duyệt riêng; V5.0 không cam kết pilot |

CI xanh chỉ chứng minh hồi quy bản chạy hiện có. G1–G4 chưa đạt, không được ghi “đã triển khai CSDL”, “đã chuẩn bảo mật” hoặc “đủ điều kiện tuyển sinh”.
