# V4.2 RC1 — Nghiệm thu tích hợp

**RC1 là ứng viên nghiệm thu, chưa phải bản Final.** Không dùng dữ liệu cá nhân thật. Giữ nguyên Core, schema và kho mặc định v22 của V4.1, bốn tài khoản demo và 10 chức năng. Cổng thí sinh kiểm tra bản chụp phiếu khớp với lúc lấy OTP giống cổng cán bộ. Đây là kiểm tra tại trang phía máy chủ; OTP vẫn là mô phỏng trong cùng ứng dụng, không phải xác thực SMS thật.

## Chạy nghiệm thu tự động

1. Giải nén vào thư mục mới, cài Visual Studio 2022 với .NET 8 SDK và workload ASP.NET. Cài Python 3.10+ nếu muốn chạy cả HTTP.
2. Nhấn đúp `NGHIEM_THU_RC1.cmd` hoặc chạy `python Tools/acceptance_rc1.py` ở thư mục solution. Nếu không có Python, `NGHIEM_THU.cmd` chỉ build/test.
3. Runner tạo `Results/RC1_<thời điểm>/` chứa `summary.txt`, `sdk.log`, `build.log`, `test.log`, `rc1.trx`, `server.log`, `http.log` tương ứng các bước đã chạy. Nếu thiếu SDK, chỉ có summary và kết quả BLOCKED. Không có kết quả thì không được ghi đạt.
4. Runner yêu cầu ít nhất 130 kết quả MSTest đã chạy, tất cả passed, không có lỗi hoặc skipped. Nếu đạt, chạy DLL web trên cổng loopback riêng, với `TUYENSINH_ACCEPTANCE_DB` trỏ đến `acceptance.sqlite3` trong thư mục tạm. Kết thúc sẽ dừng tiến trình và xóa thư mục tạm của runner. Kho v22 thông thường không bị thay đổi bởi runner.
5. HTTP kiểm tra truy cập chưa đăng nhập, CSRF, phân quyền ba vai trò, hai mã thí sinh khác nhau, nút chỉ admin, đăng xuất. Không kiểm chứng event Blazor hoặc toàn bộ an ninh thực tế.

## Checklist thao tác thủ công (sau khi gate tự động đạt)

Dùng kho giả lập mới, sao lưu kho v22 trước nếu muốn thử trên kho đang có. Không nhấn đặt lại kho nếu cần giữ dữ liệu. Đăng nhập bằng các tài khoản demo trong README. Mỗi dòng cần ghi kết quả thực tế và ảnh hoặc log nếu thất bại.

| ID | Thao tác | Kỳ vọng | Kết quả tại đóng gói |
|---|---|---|---|
| M01 | Thí sinh 01 nhập đủ 5 bước, chuyển qua lại | Không mất nháp, kiểm tra trước OTP | Chưa chạy |
| M02 | OTP sai 5 lần, hết 3 phút; lấy mã mới sau 30 giây trong cùng phiên | Mã cũ không dùng được | Chưa chạy |
| M03 | Quay lại bước trước hoặc thay đổi nội dung phiếu sau yêu cầu OTP | Không nộp bằng xác thực cũ | Chưa chạy |
| M04 | Thí sinh 02 khai cùng định danh mẫu của thí sinh 01 | Từ chối trùng căn cước | Chưa chạy |
| M05 | Tải học bạ giả lập đúng định dạng rồi OCR | Đọc gợi ý, cán bộ xác nhận, không phê duyệt tự động | Chưa chạy |
| M06 | Sai điểm học bạ, thiếu điểm cả năm lớp 12 | Cần bổ sung; không xếp hạng | Chưa chạy |
| M07 | Sai người ghi công / không thấy thân nhân; sai IELTS | Hiển thị sai lệch tương ứng | Chưa chạy |
| M08 | Nộp lại phiếu sau yêu cầu bổ sung | Tăng revision, về cuối FIFO, giữ lịch sử | Chưa chạy |
| M09 | Hai tab cán bộ xử lý trên cùng bản lưu | Tab cũ báo chưa lưu, không ghi đè | Chưa chạy |
| M10 | Tắt và mở ứng dụng sau lưu | Hồ sơ, FIFO, chứng từ, lịch sử còn nguyên | Chưa chạy |
| M11 | Thí sinh kiểm tra hồ sơ riêng, cán bộ thử truy cập quản trị | Không lộ hồ sơ người khác; không xóa kho ngoài quyền | Chưa chạy |
| M12 | Mở 10 chuyên đề và chạy thực nghiệm | Dữ liệu học độc lập, CSV có số liệu đo thực tế | Chưa chạy |
| M13 | OCR ảnh mờ, nghiêng hoặc có chữ viết tay | Gợi ý thiếu/sai phải được cán bộ kiểm tra; không suy đoán điểm | Chưa chạy |

## Kiểm thử mới

`IntegrationRc1Tests.cs`: 3 phương thức kết hợp đăng nhập tài khoản demo, OTP, CandidateWorkspace, AdmissionWorkspace và SQLite; kiểm tra vòng bổ sung, FIFO, lịch sử, hồ sơ thiếu cả năm, chứng nhận sai, cách ly tài khoản, chứng từ phiên bản cũ và thu hồi phiên. Tệp PDF fixture chỉ có chữ ký đầu tệp để thử lưu BLOB, không phải tài liệu OCR. Tất cả 130 phương thức C# chưa thực thi trong môi trường đóng gói.

## Điều kiện chốt bản Final

Build Release thành công; không còn lỗi nghiêm trọng; tất cả MSTest và HTTP đạt; checklist M01–M13 được kiểm chứng trên ứng dụng thật; báo cáo rõ hạn chế OCR, xác thực và dữ liệu giả lập. Không tự công nhận tính thật của giấy tờ, không tích hợp SMS thật, không xác định quyền ưu tiên theo quy chế chính thức. Chưa đo độ chính xác OCR thực tế; không dùng dữ liệu thật khi thử nghiệm. SQLite chưa mã hóa, tài khoản demo cố định, HTTP loopback. Không phải hệ thống tuyển sinh triển khai thật.
