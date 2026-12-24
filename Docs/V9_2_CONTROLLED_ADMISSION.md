# V9.2 — Đăng ký theo danh sách sơ tuyển
Bản mô phỏng học tập. Không nhập CCCD, số điện thoại hoặc tài liệu thật. Không xác minh VNeID, cơ sở dữ liệu dân cư hoặc gửi SMS thật.

## Sử dụng
1. Đăng nhập quản trị viên, chọn **Quản lý mã kích hoạt thí sinh** ở trang cán bộ.
2. Chọn đợt tuyển sinh. Tải mẫu CSV mở bằng Excel, hoặc nhập tệp XLSX/CSV/TSV/dán bảng gồm đúng hai cột CCCD_MAU, DIEN_THOAI_MAU. Ví dụ:
```csv
CCCD_MAU,DIEN_THOAI_MAU
CC-MAU-01,0900000001
CC-MAU-02,0900000002
```
3. Sau khi đối chiếu danh sách giả lập, bấm Cấp mã kích hoạt. Lưu/gửi riêng mã 32 ký tự cho từng người. Mã hết hạn sau 7 ngày; có thể cấp lại mã chưa kích hoạt (mã cũ mất hiệu lực).
4. Thí sinh không cần tài khoản. Chọn đợt, số điện thoại mẫu và nhập mã kích hoạt; nhập OTP mô phỏng hiển thị trên màn hình để nhận mã tra cứu hồ sơ. Mã căn cước mẫu lấy từ danh sách, không tự sửa.
5. Dùng mã tra cứu để tiếp tục hồ sơ đã có. Các mã tra cứu cấp trước V9.2 còn dùng được; cần rà soát hồ sơ cũ, vì chúng không tự trở thành danh sách đã xác minh.

## Kiểm soát
- Mỗi mã căn cước mẫu cấp một hồ sơ/đợt. Danh sách quản trị có tối đa 500 dòng/đợt; đăng ký không có trong danh sách, khác điện thoại, mã hết hạn/đã dùng và đợt đóng bị từ chối.
- Mã ngẫu nhiên 128 bit, chỉ lưu SHA-256; cập nhật dùng mã và cấp hồ sơ trong cùng transaction. OTP mô phỏng một lần, thời hạn 3 phút, tối đa 5 lần thử. Giới hạn tốc độ HTTP.
- SQL Server/SQLite tự tạo bảng candidate_roster trong kho demo. Không đổi chức năng OCR. Reset kho demo xóa cả danh sách và quyền tra cứu của đợt hiện tại.
- Không tự xác minh danh tính từ mã CCCD, ảnh, hoặc OTP giả lập. Bản triển khai thật cần quy trình duyệt danh sách đầu nguồn, dịch vụ OTP thật, xác minh danh tính chính thức được phép, bảo vệ dữ liệu cá nhân, kiểm thử bảo mật và khả năng chống quá tải; không triển khai công khai bản demo.

- Công cụ chuyển fixture SQLite → SQL Server chỉ phục vụ nghiệm thu, từ chối nguồn có danh sách cấp mã để không làm mất liên kết căn cước. Không chuyển kho V9.2 đang dùng bằng công cụ fixture; sao lưu đầy đủ cơ sở dữ liệu trước khi nâng cấp.
