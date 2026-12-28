# V5.1 Final — Bàn giao bản demo CTDL&GT + CSDL

## Phạm vi đóng băng
- Chỉ dữ liệu giả lập. Giữ giao diện nhóm, luồng nghiệp vụ Core, API và schema RC7; chỉnh nhãn kho theo provider.
- Web chạy SQLite mặc định hoặc SQL Server 2022 được chọn cho hướng phát triển. Không triển khai lên cổng tuyển sinh thật.
- Không merge tự động; kiểm tra CI của đúng commit Final, review PR, demo của nhóm và xác nhận trưởng nhóm trước khi merge.

## Chạy tại máy thành viên
1. Clone repo hoặc Fetch/Pull nhánh được trưởng nhóm duyệt; mở TuyenSinh.sln bằng Visual Studio 2022, .NET 8, chọn TuyenSinh.Web làm startup project.
2. Chạy SQLite mặc định cho demo đơn giản. SQL Server: xem [RC5](V5_1_RC5_WEB_SQL_SERVER.md), dùng DB mẫu riêng và đặt biến cấu hình ngoài Git. Không dùng mật khẩu thật trong appsettings hoặc commit.
3. Kiểm tra giao diện ghi đúng tên provider, đăng nhập cán bộ/admin demo theo README. Thí sinh không cần tài khoản; giữ mã tra cứu bí mật trong phiên demo.
4. Đối chiếu [RC7](V5_1_RC7_ACCEPTANCE.md) để xem migration fixture, kiểm tra dữ liệu, OCR PDF 2 trang, backup/restore và thực nghiệm 100/500/1000 hồ sơ. Không chạy chuyển dữ liệu trên hồ sơ thật.

## Kịch bản bảo vệ
| Vai trò | Thao tác | Kết quả cần thấy |
|---|---|---|
| Thí sinh | Bắt đầu đăng ký, điền phiếu 5 bước, nhập sai một ô, sửa, xác thực OTP mẫu | Cảnh báo có vị trí; OTP chỉ gắn nội dung đang xác thực |
| Thí sinh | Tải lại nháp, nộp phiếu, tải ảnh/PDF mẫu | Hồ sơ Pending, vị trí FIFO, chứng từ gắn phiên bản |
| Cán bộ 1/2 | Hai phiên trình duyệt độc lập, nhận/nhả/gia hạn | Chỉ một cán bộ giữ đầu hàng |
| Cán bộ | Đối chiếu học bạ và chứng nhận; cố ý thiếu chứng từ | Ghi kết quả cần bổ sung, giữ lịch sử |
| Thí sinh | Xem tiến độ, gửi yêu cầu thẩm định lại | Về cuối FIFO, không tự xác nhận |
| Cán bộ | Đối chiếu dữ liệu mẫu khớp phiếu, xem xếp hạng | Chỉ hồ sơ Verified đủ điểm mới tham gia |
| Admin | Tra cứu, thống kê, nhật ký AVL, xuất JSON | Dữ liệu theo quyền; JSON không chứa BLOB/OCR |
| Admin | Chỉ trên kho demo riêng: xác nhận reset | Xóa kho mẫu và chứng từ; không reset kho thật |

## Dữ liệu và thuật toán
SQL Server Web RC6/RC7 có 16 bảng ứng dụng, marker kỹ thuật và 2 view. Mô hình thiết kế V5.0 là định hướng, không phải danh sách bảng đang chạy. Xem tài liệu RC6 và RC7; sandbox quan hệ EF Core là project thử nghiệm riêng. Core vẫn vận hành danh sách liên kết/bảng băm, Circular Queue, Trie, Merge Sort/Binary Search, Max-Heap, AVL. SQL lưu trạng thái và dựng lại Core; không thay yêu cầu CTDL bằng câu truy vấn SQL. Các thuật toán phòng học được phân biệt nghiệp vụ thực.

## Cổng nghiệm thu Final
- CI SQLite: Release build, tối thiểu 162 MSTest đều pass, HTTP/SSR, browser thật: reconnect không reload, checklist, draft/OTP/cancel, hai cán bộ, reset kho cô lập, nộp phiếu/chứng từ, thẩm định cần bổ sung và gửi lại.
- CI SQL: kịch bản quan hệ, import/rollback, parity, benchmark, OCR, backup/restore, HTTP/SSR và cùng browser suite SQL Server.
- Kết luận pass dựa trên Actions của chính commit đang đề nghị merge; tài liệu không tự đánh dấu pass khi chưa chạy. Manual demo trên máy nhóm, review quyền, responsive, xếp hạng và trình bày SQL vẫn cần thành viên xác nhận.
- Chưa production: SMS thật, tài khoản/quyền động, nhiều đợt tuyển sinh, dữ liệu thật, quy chế được phê duyệt, bảo mật/retention/backup/khôi phục vận hành và kiểm thử tải nhiều người. Không coi OCR là xác minh giấy tờ hoặc xếp hạng mẫu là kết quả trúng tuyển.

## Sau Final
V5.2 đề xuất quản lý đợt tuyển sinh và cấu hình danh mục theo đợt; tiếp theo dashboard/báo cáo, kiểm tra bất thường hỗ trợ cán bộ, nâng cấp OCR có xác nhận thủ công. Mỗi phiên bản mở nhánh/PR riêng và regression lại V5.1. Không đổi giao diện đội nếu chưa thống nhất.
