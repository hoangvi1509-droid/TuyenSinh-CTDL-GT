# V3.1 — Phòng thực nghiệm CTDL&GT

## Mục tiêu
Trưởng nhóm Vi Văn Quyến dùng kết quả đo và lý thuyết để giải thích vì sao lựa chọn cấu trúc dữ liệu phù hợp. Đây là thực nghiệm trên dữ liệu giả lập, không phải kết quả tuyển sinh. Không đọc hoặc ghi SQLite, không dùng tên hay giấy tờ thật. Phòng học V3.0 và toàn bộ nghiệp vụ giữ nguyên.

## Cách chạy
1. Mở TuyenSinh.sln với .NET 8 SDK, chọn TuyenSinh.Web, F5. Đăng nhập canbo / CanBo!Demo22 hoặc admin / QuanTri!Demo22.
2. Chọn Thực nghiệm. Nhập số hồ sơ 1–20.000, truy vấn 1–500, seed số nguyên, 3/5/7 lượt. Chọn ngẫu nhiên, điểm tăng dần, giảm dần hoặc bằng điểm (mã vẫn khác nhau).
3. Chạy thực nghiệm. Chỉ sử dụng kết quả khi cả sáu dòng kiểm chứng đạt. Biểu đồ thời gian dùng trung vị của lượt đo. Không có số liệu mặc định.
4. Xuất CSV từng lượt. Kết quả mang tham số gốc, thời điểm UTC, môi trường runtime, setup_ms, run_ms, median_setup_ms, median_run_ms, comparisons, hits, correct. Số thực dùng dấu chấm; CSV UTF-8 BOM khi tải xuống. CSV chỉ chứa số liệu tổng hợp giả lập, không phải xuất hồ sơ nghiệp vụ.
5. Đề xuất báo cáo: n = 100, 1.000, 5.000, 10.000, 20.000; q = 200, seed = 42, 5 lượt, mỗi kịch bản một lần. Giữ cùng máy, cấu hình Release và hạn chế ứng dụng khác. Mỗi lần chạy xuất riêng, không ghi đè nếu cần giữ kết quả.

## Phương pháp
- Tạo một mảng Applicant có mã duy nhất, điểm giả lập 0..10 (ba môn dùng chung một điểm ngẫu nhiên), trộn Fisher–Yates theo seed. Kịch bản bằng điểm giữ mã khác nhau; không phải comparator hoàn toàn bằng nhau. Sắp tăng/giảm dùng comparator nghiệp vụ hoặc đảo comparator, cả khóa phụ mã cũng đảo trong kịch bản tăng.
- Ba sort nhận cùng đầu vào, tự tạo bản sao bên trong hàm. Comparator tổng điểm giảm dần, mã tăng dần khi hòa. Merge dùng mã Core hiện hành; Quick dùng pivot giữa và ba vùng, đệ quy vùng nhỏ trước; Heap dùng heap phần tử đứng sau theo comparator ở gốc, đưa lần lượt về cuối mảng. Quick/Heap không thay thế thuật toán nghiệp vụ. Kiểm chứng thứ tự và đúng hoán vị tham chiếu gốc, không chỉ tổng điểm.
- Linear Search duyệt mảng mã; Binary Search dùng bản sao Merge Sort theo mã; Hash Table dùng IdIndex và ApplicantList của Core. Tất cả nhận cùng dãy truy vấn, số hit kỳ vọng ceil(q/2), truy vấn miss có tiền tố MISS không trùng mã LAB. Có thể lặp truy vấn hit. So sánh từng kết quả với tham chiếu kỳ vọng, kể cả miss. Chi phí chuẩn bị Binary/Hash đo riêng; Linear không có chỉ mục. Hash tính số khóa trong bucket đã kiểm tra, không tính phép băm; so sánh không bao gồm chi phí dựng chỉ mục. Mỗi lượt chạy là cả q truy vấn, không phải thời gian một truy vấn.
- Stopwatch đo thời gian thực trên server; có lượt làm nóng, một lượt riêng đếm comparator/key comparison; đo không gắn callback đếm. Luân phiên thứ tự thuật toán giữa các lượt; không ép GC, không đo RAM, không tuyên bố chuẩn benchmark chuyên nghiệp. Thời gian sắp xếp gồm bản sao đầu vào, không gồm sinh dữ liệu và kiểm chứng. Setup không gồm sinh dữ liệu. Run tìm kiếm không gồm tạo chỉ mục, cấp phát mảng chứa kết quả hay kiểm chứng.
- Median setup và run là hai thống kê riêng, không phải median của tổng. CSV ghi dữ liệu từng lượt để tính thêm. Kết quả phụ thuộc JIT/GC/CPU; so sánh ở nhiều n và số truy vấn, không suy rộng từ một lần chạy.

## Kiến thức
| Giải thuật | Thời gian | Bộ nhớ phụ lõi |
|---|---|---|
| Merge Sort | O(n log n) | O(n) |
| Quick Sort | TB O(n log n), xấu nhất O(n²) | O(log n) stack nhờ đệ quy phần nhỏ |
| Heap Sort | O(n log n), xây heap O(n) | O(1) |
| Linear | O(n) mỗi truy vấn | O(1) |
| Binary | O(log n) mỗi truy vấn; chuẩn bị O(n log n) | O(1) truy vấn; O(n) chỉ mục |
| Hash | TB O(1), xấu nhất O(n); chuẩn bị TB O(n) khấu hao | O(n) chỉ mục |
Bỏ qua độ dài khóa ở các Big-O trên. Tất cả sort trả bản sao O(n), bảng bộ nhớ chỉ tính lõi. Các mã điểm bằng nhau vẫn có khóa phụ khác nhau, không đảm bảo Quick Sort chạy O(n) ở kịch bản bằng điểm. Với ít truy vấn, chi phí tạo chỉ mục có thể lớn hơn duyệt tuyến tính; với nhiều truy vấn, phân tích tổng chi phí chuẩn bị + q lần truy vấn.

## Nghiệm thu
Chạy `NGHIEM_THU.cmd` để build Release và chạy MSTest. 11 test mới kiểm tra rỗng/1 phần tử, khóa phụ, dữ liệu nguồn, comparator bằng nhau, seed, kịch bản, sáu thuật toán, đếm so sánh, giới hạn, CSV, median. `Tools/check_v31.py` chỉ kiểm tra tĩnh và mô hình Python tham chiếu, không thay C# runtime. Không đóng gói số liệu thời gian đo giả. Môi trường đóng gói thiếu .NET SDK; chưa xác nhận build/test/Blazor. Giữ nguyên kho v22, tắt bản cũ trước khi mở bản mới.
