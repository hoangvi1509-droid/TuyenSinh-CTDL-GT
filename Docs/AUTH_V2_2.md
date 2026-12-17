# V2.2 — Xác thực và phân quyền demo

## Phạm vi
Tăng cấp từ V2.1. Không thay đổi quy tắc OCR, thẩm định, tính điểm, cấu trúc Core, dữ liệu mẫu, schema workspace/documents/ocr_results. Không đưa giấy tờ thật vào ZIP. Dữ liệu và quy tắc đều là giả lập. Chỉ chạy loopback.

## Mô hình quyền
| Nghiệp vụ | Thí sinh | Cán bộ | Quản trị |
|---|---|---|---|
| Xem phiếu | Chỉ mã được gán | Toàn bộ | Toàn bộ |
| Nộp mới | Mã cố định của tài khoản, OTP | Mã ngoài vùng dành riêng, mật khẩu demo + OTP | Như cán bộ |
| Sửa phiếu | Chính mình, chỉ khi cần bổ sung | Phiếu ngoài hai mã tài khoản | Như cán bộ |
| Đính kèm/tải bản gốc | Chỉ hồ sơ mình, ghi theo trạng thái và phiên bản | Tất cả theo trạng thái và phiên bản | Như cán bộ |
| OCR, thẩm định FIFO, xếp hạng | Không | Có | Có |
| Lịch sử | Chỉ hồ sơ mình | Toàn bộ | Toàn bộ |
| Đặt lại kho, xuất toàn bộ JSON | Không | Không | Có |

Hai mã HS-TS01 và HS-TS02 gắn cố định với thisinh01 và thisinh02. Không dùng tham số URL hay ô nhập mã để đổi chủ sở hữu. CandidateWorkspace kiểm tra phiên, tài khoản, mã và số điện thoại; trả projection riêng, không cấp toàn bộ workspace cho Candidate. DocumentArchive kiểm tra quyền hồ sơ và quyền OCR ở callback trước khi gọi kho. SQL vẫn kiểm tra mã hồ sơ và ID tệp; phiên bản workspace ngăn ghi đè giữa hai tab. Lưu/ghi nhận bổ sung sử dụng Core cũ. Staff có thể nộp hộ hồ sơ ngoài vùng dành riêng; không phải quy trình tuyển sinh thật.

## Đăng nhập
Cookie ASP.NET Core: HttpOnly, SameSite Strict, 30 phút không gia hạn, xác thực principal qua phiên ngẫu nhiên 256 bit lưu server. PBKDF2-HMAC-SHA256 210.000 vòng, salt ngẫu nhiên, so sánh fixed time. Tài khoản demo cố định ở server, hash sinh lại lúc khởi động; không lưu mật khẩu/OTP trong SQLite. Không dùng tham số redirect từ người dùng. Login/logout POST kiểm tra antiforgery token. Login POST giới hạn 12 lượt/phút toàn tiến trình. Từ chối địa chỉ và host ngoài loopback; không bật TLS trên profile demo HTTP, không triển khai public. Phiên bị thu hồi khi đăng xuất, hết hạn hoặc khởi động lại; provider kiểm tra lại circuit mỗi 5 giây, thao tác nhạy cảm còn kiểm tra tại server trước khi lưu/đọc. Không thể thu hồi thông tin đã hiển thị trong trình duyệt trước đó. Không có quản lý tài khoản thật, khôi phục mật khẩu, phân quyền chi tiết theo đơn vị, audit người thực hiện cho mọi thao tác, mã hóa DB, chống tấn công quy mô production hoặc kiểm thử bảo mật độc lập. OTP sinh bằng logic cũ và xuất hiện trên cùng trang; là bước mô phỏng, không phải xác thực sở hữu điện thoại thật. 

## Vị trí DB
V2.2 dùng `%LOCALAPPDATA%/TuyenSinhBTL/v22/admissions.sqlite3`. V2.1 không bị sửa. Không di trú tự động dữ liệu cũ để tránh đưa dữ liệu không có định danh chủ sở hữu vào phân hệ mới. Chạy lần đầu có 36 hồ sơ mẫu. Admin có thể reset với xác nhận; thao tác xóa hồ sơ, lịch sử, chứng từ, OCR, không xóa tài khoản demo. Không nhập dữ liệu cá nhân thật.

## Demo và checklist nghiệm thu runtime
1. Mở solution .NET 8, F5 (localhost:5217). Chạy `NGHIEM_THU.cmd` để build/test.
2. Chưa đăng nhập: mở `/` và `/candidate` → chuyển `/login`. Sai mật khẩu → báo lỗi chung. POST không có CSRF → 400. Chạy `python Tools/check_http_v22.py` khi app hoạt động (chỉ đọc trang và đăng nhập/đăng xuất, không thay đổi hồ sơ).
3. Đăng nhập admin `QuanTri!Demo22` → Bắt đầu phiên trống nếu muốn demo độc lập; xác nhận xóa dữ liệu demo cũ nếu cần. Đăng xuất.
4. `thisinh01 / ThiSinh01!Demo` → Nhập phiếu → Điền mẫu → gửi và xác nhận OTP → nộp → kiểm tra FIFO. Tải ảnh học bạ giả lập vào kho riêng. Không thể mở `/`, không có nút thẩm định/OCR hay xuất toàn bộ.
5. `thisinh02 / ThiSinh02!Demo` → phải không thấy mã HS-TS01, chứng từ hay nhật ký của tài khoản thứ nhất. Nộp phiếu thứ hai; nạp lại trạng thái.
6. `canbo / CanBo!Demo22` → Kiểm tra FIFO → đối chiếu phiếu đầu, cố ý để thiếu học bạ → ghi kết quả. Không có nút reset, xuất toàn bộ JSON hoặc sửa trực tiếp phiếu thí sinh. Cổng `/candidate` bị từ chối. OCR và chức năng cũ hoạt động như V2.1.
7. Quay lại thí sinh 01 → Nạp lại tiến độ → thấy yêu cầu bổ sung → chỉnh phiếu với OTP mới hoặc bổ sung chứng từ + ghi chú → kiểm tra trở lại cuối FIFO và lịch sử cũ còn nguyên. Thí sinh 02 không thấy chi tiết lịch sử 01.
8. Thử hai tab/circuit cùng phiên, đăng xuất tab A → tab B bị từ chối lưu/đọc mới, giao diện revalidate. Thử hết hạn 30 phút. Kiểm tra xung đột workspace sau khi cán bộ và thí sinh đồng thời thay đổi.
9. Đăng nhập admin → kiểm tra quyền xuất JSON/reset. Kiểm tra reset chỉ khi xác nhận. Tắt rồi mở lại web → hồ sơ đã lưu tồn tại, phiên đăng nhập cũ hết hiệu lực. 

## Kiểm thử bàn giao
11 phương thức MSTest mới (`AuthorizationTests.cs`): sai mật khẩu, quyền vai trò, principal giả, thu hồi/timeout, chống truy cập chéo, OTP, chỉnh sửa sai trạng thái, lịch sử/FIFO và xung đột, chứng từ/OCR, bổ sung. Cộng 76 cũ = 87 phương thức. Các test được viết nhưng không chạy được ở môi trường thiếu .NET SDK. `check_v22.py` chạy các kiểm tra cũ và kiểm tra tĩnh mới; không phải pentest. `check_http_v22.py` cung cấp phép kiểm tra runtime sau khi chạy app. Không ghi kết quả HTTP hoặc C# giả.
