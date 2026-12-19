# V5.0 — Phân công liên môn (đề xuất để trưởng nhóm duyệt)

Giữ 10 thành viên và chuyên môn CTDL&GT đã đề xuất trong PHAN_CONG.md. Ở sprint thiết kế, mỗi người bàn giao tài liệu/fixture độc lập; chưa phân vùng code production chính thức. Không nhận diện tài khoản GitHub theo tên thật; chỉ assign sau khi trưởng nhóm xác nhận username và thành viên có quyền truy cập.

| Người phụ trách | CTDL&GT giữ lại | Nhiệm vụ liên môn / đầu ra sprint thiết kế |
|---|---|---|
| Vi Văn Quyến (trưởng nhóm) | Merge/Quick/Heap Sort, thực nghiệm | ADR, kế hoạch tích hợp, CI, test matrix (R01/MIG02/PERF01) và tiêu chí pilot; kiểm tra PR, giữ test baseline |
| Trần Hồng Duy | Linked List | ERD, PK/FK, chuẩn hóa hồ sơ/phiếu/phiên bản; đề xuất migration mapping (DB01/MIG01) |
| Lò Khánh Toàn | Hash Table | Quy tắc định danh/chống trùng theo đợt, chuẩn hóa khóa; test trùng, concurrency và privacy |
| Nguyễn Mai Thành | Trie | Thiết kế tìm kiếm họ tên/mã, pagination, phân quyền kết quả; bộ fixture tìm kiếm có dấu/không dấu |
| Lê Nguyễn Diệu Lan | Max-Heap | So sánh Max-Heap xếp hạng mẫu với FIFO thẩm định; fixture ranking tách riêng, không đổi chính sách FIFO (TX02) |
| Phạm Trúc Linh | Binary Search | Truy vấn SQL, Index, EXPLAIN; tiêu chí benchmark theo n và số truy vấn, query plan trên dữ liệu giả lập |
| Hoàng Tiến Dũng | Greedy, Top K | Danh mục đợt/ngành/phương thức/chỉ tiêu/rule version; tách mô phỏng khỏi quyết định thật |
| Lâm Gia Huy | AVL Tree | Audit event schema, truy vết, quyền xem, retention; test lịch sử bất biến và dữ liệu không lộ |
| Nguyễn Ngọc Thành Thắng | Circular Queue | Circular Queue, kiểm thử claim/nhả/requeue (TX02/TX04); phối hợp kho chứng từ/OCR và evidence_set; fixture thiếu/khớp/sai/chưa rõ, HKI khác cả năm |
| Đỗ Hùng Phong | Graph, BFS | Workflow/state machine, RBAC, MFA/OTP; sơ đồ trình tự và negative tests chéo quyền/OTP hết hạn |

## Tiêu chí chung

- Mỗi đầu ra có use case, input/output, ngoại lệ, bất biến, phân tích Big-O nếu phù hợp và ít nhất ba tình huống kiểm thử.
- Không chỉnh file nghiệp vụ chung trước khi chốt interface/schema. Nếu hai nhiệm vụ phụ thuộc, review hợp đồng trước rồi mới lập trình.
- Chỉ dùng dữ liệu giả lập; không commit tài liệu thật hoặc thông tin cá nhân.
- Trưởng nhóm duyệt thiết kế chung, sau đó tách Issue thực thi và nhánh theo từng task; mỗi PR vào develop phải chạy CI.
- Không bắt buộc thành viên tự cài đặt mật mã hoặc database engine. CTDL&GT tự cài đặt dùng cho lab/nghiên cứu hoặc nghiệp vụ khi hợp lý; production ưu tiên thư viện chuẩn đã thẩm định.

Trưởng nhóm học lý thuyết, Big-O, kiểm thử, nghiệm thu tích hợp; không bắt buộc tự viết lại thuật toán. Phạm vi trên là đề xuất, chưa assign chính thức, chưa có lịch sprint do chưa biết thời hạn mới của giảng viên.
