# V5.1 RC7 — Nghiệm thu tiền Final

## Chuyển dữ liệu thử nghiệm SQLite sang Web SQL
Chỉ kiểm thử nội bộ `--verify`, không cung cấp tham số đường dẫn SQLite hay database đích. Fixture do tiến trình tạo và đóng writer trước khi đọc read-only. Không mở kho người dùng, không dùng dữ liệu thật.
- SQL Web đích mới có tên ngẫu nhiên, bắt buộc không có bảng. Nhập workspace cùng version, grant (hash mã tra cứu, không mã bí mật thô), nháp/etag, tài liệu bytes và ID, OCR và nhật ký cán bộ. Không nhập lease/session/token; từ chối nguồn còn lease.
- So từng cột và bytes sau ghi, tạo quan hệ v2 và dựng lại Core, kiểm tra parity; toàn bộ DDL và dữ liệu cùng giao dịch. Lỗi giả lập trước commit rollback cả DB schema; không ghi đè đích đã dùng. Không sửa tệp nguồn; kiểm SHA-256. Legacy thiếu phiên bản được đánh dấu, không tạo dữ liệu giả.
- Kiểm thử mã tra cứu cũ hoạt động sau chuyển, bản nháp mở được, tài liệu mới dùng ID không trùng. Khác RC2 archive, đây là migration thử nghiệm tương thích Web chứ không phải cutover thực tế.

## Hiệu năng
RC6 có truy vấn học bạ/điểm theo từng hồ sơ và item theo từng lượt. RC7 đọc theo result set có thứ tự, gom bằng mảng/list và ordinal. Chi phí số lượt SQL đọc cho các bảng quan hệ cố định (8 truy vấn), không tăng tuyến tính theo số hồ sơ. Khối lượng dữ liệu đọc vẫn tăng theo số hồ sơ, điểm và lịch sử; Core invariant và toàn bộ write transaction vẫn có chi phí tăng theo dữ liệu. Kịch bản 100/500/1000 hồ sơ mẫu, 40 lượt thẩm định, đo Stopwatch thời gian lưu/tải (một lượt/kịch bản), kiểm FIFO, tìm kiếm nhị phân, xếp hạng và invariant. Đọc log CI `BENCH Web SQL`; không suy diễn SLA.

## OCR, sao lưu, phục hồi
- PDF tổng hợp 2 trang: tiêu đề và bảng điểm mẫu. Poppler chuyển đúng trang, Tesseract nhận dạng chữ/số, lưu kết quả và TSV vào SQL. Không đánh giá tỷ lệ chính xác hồ sơ thật; cán bộ vẫn đối chiếu thủ công.
- Trên container CI riêng: BACKUP COPY_ONLY + CHECKSUM, VERIFYONLY, RESTORE WITH MOVE đến kho ngẫu nhiên khác; kiểm bản chụp, FIFO, receipt hash, BLOB. Không dùng REPLACE hoặc ghi đè DB đang có. File backup có dữ liệu demo và hash, không commit/đính kèm; container bị hủy cuối CI. Bật bằng TUYENSINH_BACKUP_ENGINE_TEST=1 chỉ trong container CI. Không phải quy trình backup production.

## CTDL/GT còn được giữ
| Cấu trúc/giải thuật | Nghiệp vụ / vị trí |
|---|---|
| Danh sách liên kết + bảng băm tự cài | AdmissionWorkspace.All/Find, lưu và truy xuất hồ sơ |
| Circular Queue (FIFO) | Pending/ReviewNext, nhận và nộp lại cuối hàng |
| Trie | SearchPrefix theo tên |
| Merge Sort + Binary Search | FindBinary và thống kê khoảng điểm |
| Max-Heap | Rank theo nhóm, chỉ hồ sơ Verified có điểm đủ |
| AVL Tree | Logs/ApplicantTimeline, nhật ký theo sequence |
| Quick Sort, Heap Sort, Top K, Graph/BFS | Phòng học/thực nghiệm riêng, không gán nhầm vào luồng xét tuyển nếu chưa dùng |
Không thay Core bằng truy vấn SQL; SQL giữ dữ liệu, Core xử lý nghiệp vụ. Phân biệt độ phức tạp thuật toán với thời gian end-to-end gồm DB, serialization và xác thực.

## Checklist bàn giao
- CI: regression 162 MSTest, SQL native sandbox, RC5->RC6, Web SQL HTTP/SSR, SQLite->Web SQL fixture, OCR 2 trang, backup restore, benchmark.
- Thành viên clone/checkout nhánh, chạy Visual Studio/SSMS theo Docs/V5_1_RC5_WEB_SQL_SERVER.md; xem truy vấn theo RC6.
- Trước bản Final demo: kiểm thử thủ công Blazor trên cả provider, đặc biệt reconnect, nhập phiếu 5 bước, tải chứng từ, 2 tab/cán bộ, reset admin; kiểm code mới nhất và review PR.
- Không tự merge/cutover. Chưa production: nhiều kỳ thực, quyền động, SMS thật, mã hóa backup và quản trị khóa, retention, đánh giá bảo mật độc lập, đo tải nhiều người và OCR học bạ thật vẫn cần kế hoạch riêng.
