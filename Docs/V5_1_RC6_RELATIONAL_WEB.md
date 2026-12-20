# V5.1 RC6 — Kho quan hệ Web SQL Server

RC6 tích hợp cấu trúc quan hệ của RC4 vào đường lưu Web RC5, phù hợp Core hiện có (không liên kết EF sandbox trực tiếp, không áp dụng nguyên xi 25 bảng/đa kỳ). Web SQL có 7 bảng phụ trợ + 9 bảng quan hệ, 1 marker, 2 view. SQLite mặc định như trước.

- rel_versions giữ khai báo bất biến theo mã + revision; rel_current giữ phiên bản/trạng thái hiện hành, kết quả/chứng từ đối chiếu; rel_academic_years, rel_academic_scores, rel_subjects chuẩn hóa trường, lớp, 4 kỳ và 10 môn, giữ NULL.
- rel_fifo có FK đến đúng mã/revision hiện hành, rel_audit và rel_reviews/rel_review_items giữ lịch sử Core. Các bảng hiện hành được tái tạo giao dịch mỗi lần lưu; lịch sử revision không xóa trừ reset demo. Hai view đánh dấu minh chứng/lần thẩm định cũ có hay không snapshot revision, không tạo dữ liệu lịch sử giả. Kho RC5 không có FK revision tài liệu vì có dữ liệu legacy thiếu snapshot, nhưng upload mới đi qua kiểm tra Core/revision.
- Web đọc trạng thái quan hệ để dựng lại Core, lấy điểm từ bảng môn/lớp; đối chiếu đầy đủ bản chụp JSON cũ, từ chối khi sai. JSON giữ phần khai báo rộng và làm đối chứng, không tự fallback. SQL transaction chung bảo đảm version, FIFO, dữ liệu quan hệ và snapshot cùng commit hoặc rollback. Core vẫn chạy danh sách, index, queue, AVL, thuật toán xếp hạng.
- Nâng cấp tự động **chỉ** kho demo SQL RC5 v1 có marker, cùng transaction khóa; tạo bảng, backfill current revision, kiểm tra parity, bump marker 2 để binary RC5 không ghi vào kho đã nâng cấp. Không thay dữ liệu SQLite, không đọc kho thật. Lịch sử trước RC6 chỉ có snapshot hiện hành, không suy diễn revision cũ. Nếu SQL precision điểm >8 chữ số thập phân, rollback và báo lỗi; sao lưu kho demo trước khi nâng cấp.
- Các truy vấn mẫu (SSMS):

```sql
SELECT code,revision,state FROM dbo.rel_current ORDER BY ordinal;
SELECT code,revision,grade,term,subject_id,score FROM dbo.rel_academic_scores ORDER BY code,revision,grade,term,subject_id;
SELECT position,code,revision FROM dbo.rel_fifo ORDER BY position;
SELECT [sequence],code,revision,outcome,has_version_snapshot FROM dbo.rel_review_versions;
SELECT id,applicant_id,revision,has_version_snapshot FROM dbo.rel_document_versions;
```
term: 0=cả năm, 1=HK1, 2=HK2, 3=đánh giá lại. state: 0=Pending, 1=NeedsCorrection, 2=Verified, 3=Archived.

## Kiểm thử/giới hạn
CI kiểm thử Web SQL thật, RC5 nâng cấp và rollback DDL, immutable revision, link tài liệu, phát hiện sai khác dữ liệu quan hệ, FIFO, 162 MSTest regression, HTTP/SSR. Không dùng dữ liệu thật. Kiến trúc vẫn khóa toàn workspace, tái tạo các bảng hiện hành mỗi lần ghi; không tối ưu cho tải lớn hoặc nhiều kỳ. Chưa migration SQLite thực sang Web, kiểm thử OCR thực bằng PDF tổng hợp (Poppler/Tesseract), chưa đo độ chính xác OCR học bạ thực hoặc Blazor tương tác SQL đầy đủ, chưa production. Cài đặt theo tài liệu RC5.
