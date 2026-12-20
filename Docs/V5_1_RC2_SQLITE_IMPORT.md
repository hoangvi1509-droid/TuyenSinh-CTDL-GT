# V5.1 RC2 — Nhập SQLite fixture sang SQL Server

**Phạm vi:** sandbox độc lập. Website V4.8 vẫn chạy SQLite, không thay Core, CSS, theme, logo, API hay kho SQLite thường. Không nhận đường dẫn file nguồn hoặc database đích từ người dùng. Dữ liệu cá nhân thật không được sử dụng.

## Quy trình
1. Tạo thư mục tạm riêng bằng Directory.CreateTempSubdirectory và dùng chính SqliteWorkspaceStore của V4.8 để ghi fixture (Core sample, phiếu FULL/HKI và hồ sơ WEB mẫu nộp qua OTP demo).
2. Ghi chứng từ PDF giả lập revision cũ/mới, OCR mẫu theo trang, một nháp chưa nộp, hai metadata access, thao tác nhận/gia hạn/nhả hồ sơ. Đóng toàn bộ lease trước export.
3. Đóng pool SQLite, lấy checksum SHA-256 tệp; mở lại Mode=ReadOnly, kiểm tra integrity_check, foreign_key_check và AdmissionWorkspace.CheckInvariant. Truy vấn cột whitelist, **không đọc receipt_hash/phone từ grant, etag, token hoặc session_id**.
4. Import tất cả bảng quan hệ và staging archive trong **một transaction SQL Server**; reconcile trước commit. File hash và version nguồn lưu manifest, hash snapshot Core lưu ImportBatch.
5. Import lại cùng nguồn, kiểm tra không nhân bản; file checksum không đổi. Thư mục tạm được dọn khi chạy xong. Không mở dữ liệu người dùng.

## 7 bảng bổ sung (18 bảng nghiệp vụ sandbox tổng cộng)
| Bảng | Ánh xạ | Lý do |
|---|---|---|
| SqliteImportManifests | version/hash SQLite, counts | Bằng chứng nguồn và replay |
| ImportedAccess | ID, thời điểm tạo, đã nộp/chưa nộp | Chỉ metadata, không cấp quyền, không import bí mật |
| ImportedDrafts | base revision, saved/expiry, payload | Bản chụp nháp; không ETag cũ, không tự mở phiên |
| ImportedDocuments | source ID, applicant, revision, loại/tên/MIME, thời gian, BLOB, SHA-256 | Giữ byte-for-byte và đánh dấu thiếu version lịch sử |
| ImportedOcr | document/page, text/TSV, thời gian | FK đúng document, CHECK page |
| ImportedActivities | nhật ký nhận/nhả/gia hạn, mã, revision, cán bộ, thời gian | Không token/lease; bảo toàn sự kiện |
| ImportedApplicantSnapshots | JSON bản khai hiện hành đầy đủ + FK revision | Lưu nguồn để đối chiếu những trường chưa chuẩn hóa; không dùng snapshot làm write model |

Nháp chưa nộp chỉ có metadata source access và draft; không xuất hiện trong applications hoặc FIFO. Dữ liệu form và ảnh ở đây chỉ là giả lập tạo trong tiến trình. Bản khai lịch sử không có full snapshot không được tạo giả: lưu liên kết source ID/revision và cờ HasVersionSnapshot. BLOB được giữ trong SQL Server **chỉ cho sandbox**; kiến trúc kho riêng/quarantine vẫn cần triển khai sau.

## Repository đọc (chưa nối Web)
SqlAdmissionRepository có FindAsync, ListAsync (pagination 1..100), PendingAsync (sequence), GetDocumentAsync theo đợt + mã hồ sơ + ID tệp. Chỉ đọc projection/bản chụp import. Caller cung cấp scope đợt; **không phải authorization service** và không thay thế CTDL&GT. Không có các thao tác ghi phiếu/claim/OTP trên SQL. Race và transaction ghi nghiệp vụ là RC3.

## Chạy
Dùng hướng dẫn [V5.1 RC1](V5_1_SQLSERVER_SANDBOX.md), tiếp tục biến môi trường TUYENSINH_SQLSERVER chỉ tới master local. Lệnh:
```powershell
dotnet run --project TuyenSinh.SqlSandbox -c Release -- --verify
```
Mỗi lần sinh DB mới TuyenSinhSandbox_<GUID> và file SQLite tạm; không cần chỉ đường dẫn SQLite. `--demo` import/replay; `--verify` thêm thử lỗi giả lập sau khi archive/BLOB đã SaveChanges nhưng trước commit, xác nhận cả 18 bảng rỗng sau rollback, rồi import lại; kiểm tra FK, CHECK, filtered index, rowversion, repository scope, migration DOWN/UP.
 
## Nghiệm thu dự kiến
- 39 hồ sơ đã nộp (38 fixture cũ + 1 WEB); nháp chưa nộp không tính.
- 360 ô điểm đủ 4 nhóm kỳ, các NULL giữ nguyên; FIFO đúng thứ tự source.
- 3 chứng từ và 3 OCR trang, 2 metadata access, 1 nháp, nhật ký phân công đầy đủ; một tệp revision cũ không có version snapshot. Hash BLOB và hash tệp SQLite nguồn không đổi.
- Rollback toàn giao dịch khi inject lỗi; replay cùng file không nhân bản; migration Down/Up vẫn chỉ chạy DB mới.
- CI cổng cũ 162 MSTest + browser, cổng SQL Server riêng. Chỉ ghi đạt khi CI xanh.

## Giới hạn và bước tiếp
Chưa chuyển data thật, chưa cấp lại mã tra cứu, chưa bỏ SQLite; snapshot các trường khai báo chi tiết ở staging, chưa chuẩn hóa toàn bộ. Migration thứ hai vẫn là DDL viết tay; chưa có model snapshot scaffold. Không restore phiên/lease cũ, không thay policy quyền. V5.1 RC3 đề xuất triển khai repository ghi thẩm định FIFO, lease, audit/rollback trong SQL sandbox và negative tests; sau parity đầy đủ mới xét nối Web.
