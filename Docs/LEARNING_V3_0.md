# V3.0 — Phòng học cấu trúc dữ liệu và giải thuật

## Mục đích
Cổng học dành cho cán bộ/admin (cùng quyền mục CTDL&GT cũ), dùng mẫu giả lập tối đa 10 phần tử để diễn giải thuật toán. Không nạp hồ sơ từ SQLite, không thay đổi phiên làm việc. Không thay đổi quy tắc xét tuyển, schema hoặc OTP. Phân công dưới đây kế thừa phương án đề xuất trong `PHAN_CONG.md`, chưa tự quyết thay nhóm.

## Thao tác
1. Mở TuyenSinh.sln bằng Visual Studio 2022, .NET 8. Chọn TuyenSinh.Web, nhấn F5.
2. Đăng nhập canbo / CanBo!Demo22 hoặc admin / QuanTri!Demo22. Chọn **CTDL & GT**.
3. Chọn chuyên đề. Bên trái là khái niệm, ứng dụng, Big-O, vị trí mã nguồn và một câu vấn đáp. Bên phải là dữ liệu nhập, ảnh trạng thái và các nút Đầu/Lùi/Tiếp/Cuối. Có thể mở danh sách bước và nhảy trực tiếp.
4. Sửa dữ liệu và nhấn Chạy mô phỏng. Bấm Dữ liệu mặc định để làm lại. Trên mobile sơ đồ cây dài cuộn trong vùng riêng.
5. Tập nói: đầu vào → cấu trúc lưu trữ → bước quyết định → đầu ra → Big-O → ứng dụng. Không bắt buộc viết lại chương trình.

## Ví dụ kiểm tra kỳ vọng (chưa chạy MSTest .NET)
| Chuyên đề | Người phụ trách | Thử | Kết quả kỳ vọng |
|---|---|---|---|
| Linked List | Trần Hồng Duy | 12,7,25 | head HS12, tail HS25, tìm HS25 sau 3 lượt |
| Circular Queue | Nguyễn Ngọc Thành Thắng | 1,2,3,4,5,6 | head dịch, thêm vào ô 0, mở rộng, lấy 1..6 theo FIFO |
| Hash Table | Lò Khánh Toàn | Mẫu tự sinh | HS001 và HS008 cùng bucket 52; giữ cả hai; từ chối mã trùng |
| Trie | Nguyễn Mai Thành | AN | AN, ANH, AN NA; thử BẢ và BA để thấy giữ dấu |
| Merge Sort | Vi Văn Quyến | 21,14,28,21,17,25 | 28,25,21,21,17,14; hai điểm 21 theo mã HS01 trước HS04 |
| Binary Search | Phạm Trúc Linh | 19,3,27,8,12,35; tìm 12 hoặc 99 | HS12 tìm được; HS99 không tìm thấy; mảng được sắp trước |
| Max-Heap | Lê Nguyễn Diệu Lan | 10,25,20,25 | Pop HS02, HS04, HS03, HS01 |
| Top K | Hoàng Tiến Dũng | 10,25,25; K=2 | HS02, HS03; thử K=0 và K>n |
| AVL | Lâm Gia Huy | 30,10,20 | LR, gốc 20, trái 10, phải 30; thử LL/RR/RL |
| Graph/BFS | Đỗ Hùng Phong | Cần bổ sung → Đã kiểm tra | Qua Chờ kiểm tra, 2 cạnh; Đã lưu trữ → Chờ kiểm tra: không có đường |

## Triển khai
`LearningLab.cs` tạo các cấu trúc mới, chạy trên đối tượng mẫu và lưu ảnh trạng thái dưới dạng chuỗi/mảng; `LearningLabView.razor` phát lại từng bước; `LabTreeView.razor` vẽ cây đệ quy. Các hàm hiện có vẫn là điểm vào của nghiệp vụ; thêm callback nội bộ vào Merge Sort, Binary Search, ScoreHeap, Workflow, IdIndex, NameTrie và AuditAvl. Khi gọi bình thường callback null, không thu ảnh. `ReviewQueue` thêm constructor nội bộ dung lượng 4 cho demo; constructor công khai vẫn giữ 16. Linked List dùng Items; trạng thái cây/bucket/queue được sao chép để không giữ tham chiếu nút.

Merge Sort hiển thị trước chia và sau mỗi lần trộn, không mô phỏng từng phép gán. AVL cho thấy trạng thái sau lần chèn hoàn tất và tên phép xoay, chưa vẽ riêng từng phép xoay trung gian. Heap hiển thị cả giai đoạn chưa vun xong. BFS dùng ma trận kề thực tế nên O(V²), không phải O(V+E) trong trường hợp tổng quát của bản hiện tại. Top K minh họa dừng sau K, còn Rank hiện tại Pop hết để hiển thị tất cả hạng. Trie tìm theo tiền tố chuẩn hóa có dấu, duyệt List con; không khẳng định O(L) độc lập với số cạnh con. Độ phức tạp hiển thị cho thuật toán nghiệp vụ, không bao gồm việc lưu tất cả ảnh bước. Lab chỉ dành cho học, không thay phòng thực nghiệm hiệu năng.

## Kiểm thử
- `LearningLabTests.cs`: 13 phương thức, gồm mặc định 10 chuyên đề, FIFO, va chạm băm, Unicode, chia/trộn, tìm thấy/không thấy, thứ tự Heap, Top K biên, 4 phép xoay, BFS, đầu vào sai, cách ly dữ liệu.
- `python Tools/check_v30.py`: nối tiếp kiểm tra V2.3; đối chiếu tham chiếu băm/sắp xếp/FIFO bằng Python.
- `python Tools/check_lab_layout.py`: cần playwright và Chromium; 3 mẫu HTML dựng lại × 5 viewport. Không phải kiểm tra runtime Blazor. Đặt biến CHROMIUM nếu đường dẫn khác.
- `NGHIEM_THU.cmd`: Build Release và chạy MSTest. Môi trường tạo ZIP không có .NET SDK, chưa thể xác nhận biên dịch hoặc runtime. Không dùng dữ liệu thật.
