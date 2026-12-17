# V4.0
- Thêm theme-v40.css sau app.css để đổi phong cách nhưng bảo toàn layout cũ và các class đang được sử dụng.
- Home: điều hướng có số và aria-current, skip link, thanh trạng thái SQLite gọn, màu nhóm chỉ số.
- Candidate: đồng bộ tiêu đề, skip link, khu nội dung và footer; giữ nguyên code C#.
- AuthPages: khung HTML mới, cập nhật nhãn V4.0. Giữ nguyên endpoint và kiểm tra bảo mật.
- Thêm tài liệu và công cụ kiểm tra bố cục. Không đổi Core, Tests, schema, đường dẫn database v22, hay cơ chế OTP/OCR.
- 116 phương thức MSTest chưa thực thi; chỉ có kiểm tra tĩnh, tham chiếu và mẫu Chromium.
