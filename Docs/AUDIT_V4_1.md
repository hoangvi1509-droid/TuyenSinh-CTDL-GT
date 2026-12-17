# V4.1 – Rà soát nghiệp vụ (trước nghiệm thu)

## Phạm vi và phát hiện
Rà soát các lớp AdmissionWorkspace, Exam2026, Registration, luồng thẩm định và xác thực trong Home, đối chiếu với CandidateWorkspace, SQLite và các kiểm thử sẵn có. Đây là sản phẩm bài tập lớn, chỉ dùng dữ liệu giả lập, không phải kết luận an ninh hoặc pháp lý.

| ID | Phát hiện trong V4.0 | Thay đổi V4.1 |
|---|---|---|
| A01 | Chống trùng mã phiếu nhưng cùng căn cước mẫu có thể xuất hiện ở mã khác | Quét định danh chuẩn hóa trước tiêu thụ OTP; giữ quyền sở hữu khi lưu trữ; từ chối nạp kho có trùng định danh |
| A02 | Find, All, Trie, Binary Search, Rank và ReviewNext trả tham chiếu mảng/đối tượng mutable | Trả bản sao sâu của phiếu, bảng điểm, chứng từ và kết quả; chỉ thao tác nghiệp vụ được đổi dữ liệu |
| A03 | Khi nạp JSON, trạng thái đã kiểm tra chưa được so đủ với nội dung chứng từ và lần thẩm định | Kiểm tra kết quả hiện hành và lịch sử cùng phiên bản, đối chiếu lại tên trường/cờ khớp; trạng thái phải phù hợp với cờ giấy tờ |
| A04 | Mảng HK I, HK II, đánh giá lại chưa được kiểm tra nhất quán | Kiểm tra mỗi mảng có 10 ô và giá trị null hoặc 0–10; dữ liệu chứng từ sai cấu trúc bị từ chối trước khi lấy đầu FIFO |
| A05 | Cổng cán bộ có thể sửa nội dung sau lấy OTP nhưng vẫn giữ xác thực | Gắn OTP với bản chụp nội dung phiếu khi yêu cầu; chỉ cho nộp nếu bản chụp không đổi và OTP còn hiệu lực |
| A06 | Ghi kết quả có thể hiện thông báo như đã lưu dù ghi SQLite thất bại | Thông báo rõ chưa lưu và chặn thẩm định tiếp nếu còn thay đổi chưa lưu; cho lưu lại hoặc nạp lại |

### Big-O bổ sung
A01 dùng duyệt danh sách O(n) lần so sánh định danh (chưa tính độ dài chuỗi), không thay thế Hash Table tra cứu mã phiếu. A02 thêm chi phí sao chép theo kích thước hồ sơ/chứng từ trong bộ nhớ, không sao chép BLOB SQLite. A03 rà lịch sử bằng duyệt danh sách; không dùng cho phòng benchmark và có thể tốn O(n*r + n²) với n hồ sơ và r lượt thẩm định. Đủ cho quy mô demo; chưa tối ưu hệ thống lớn.

## Khả năng tương thích
Giữ nguyên schema SQLite, vị trí v22, tài khoản demo và dữ liệu cũ hợp lệ. Trước khi chạy, tắt bản cũ và sao lưu `%LOCALAPPDATA%/TuyenSinhBTL/v22/` khi không có tiến trình dùng kho. Nếu kho không mở do bất biến mới, không tự xóa hoặc ghi đè, giữ bản sao và rà soát nguyên nhân. Không có công cụ di trú tự động cho kho bị trùng định danh.

## Kiểm thử
11 phương thức mới trong `TuyenSinh.Tests/AuditV41Tests.cs`: trùng căn cước, hồ sơ đã lưu trữ, sửa đúng mã, sửa vào định danh của hồ sơ khác, bản sao dữ liệu, bản sao sau thẩm định, mảng kỳ lỗi, từ chối chứng từ lỗi trước dequeue, chứng từ bị thay đổi trong snapshot, thiếu lịch sử, trùng định danh trong snapshot, khôi phục bản hợp lệ (một số tình huống gộp trong một phương thức). Tổng 127 phương thức. `python Tools/check_v41.py` chạy các kiểm tra tĩnh và mô hình tham chiếu từ phiên bản trước; không thay thế chạy C#.

Nghiệm thu trên Visual Studio: chạy `NGHIEM_THU.cmd`; nếu Build Release lỗi, lưu mã lỗi/tệp/dòng. Sau đó kiểm tra 3 vai trò, OTP hết hạn/sai 5 lần, chỉnh phiếu sau OTP, hồ sơ thiếu điểm cả năm lớp 12, học bạ sai điểm, ưu tiên sai quan hệ, IELTS sai điểm, nộp lại FIFO, lưu/nạp SQLite và xung đột hai tab. Kiểm tra thủ công cổng cán bộ trên hai tab để xác nhận thông báo chưa lưu khi stale version; tải lại trước khi thẩm định tiếp. Chạy `Tools/check_http_v22.py` theo tài liệu AUTH_V2_2 khi web đã chạy.

## Giới hạn còn lại
- OTP hiển thị trong ứng dụng, chỉ mô phỏng; không gửi SMS thực tế, không phải MFA production. Giới hạn gửi lại theo phiên demo.
- OCR, đối chiếu dữ liệu và dấu xác nhận không chứng minh thật/giả giấy tờ. Cán bộ có thể nhập dữ liệu đối chiếu thủ công hoặc tạo dữ liệu khớp để demo; chưa có ràng buộc bắt buộc nguồn OCR tới từng tệp/trang và phiên bản chứng từ. Không dùng kết quả để tuyển sinh thật.
- Kiểm tra snapshot phát hiện nhiều mâu thuẫn nghiệp vụ, không phải chữ ký số hoặc chống người có quyền sửa trực tiếp DB; so cờ khớp/tên trường khi tính lại để tránh khác biệt locale; không xác thực tuyệt đối mọi chuỗi hiển thị.
- Chưa thực thi .NET 8, MSTest, Blazor hoặc kiểm thử tích hợp HTTP trong môi trường đóng gói. Không tuyên bố bản RC hay Final đã đạt nghiệm thu.
