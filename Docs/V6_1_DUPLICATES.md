# V6.1 · Rà soát hồ sơ có thể trùng

Trong cùng một đợt, tạo một phiếu bằng **Điền mẫu**, đổi họ tên thành “Nguyen Minh Anh”, giữ ngày sinh 2008-01-01 và nộp. Ở phiên khác nộp mẫu A “Nguyễn Minh Anh” có cùng ngày sinh. Dùng hai mã căn cước mẫu khác nhau.

1. Đăng nhập cán bộ, vào **Thẩm định**, nhận hồ sơ tiếp theo. Nếu phát hiện cặp cần xem, mở phần **Hồ sơ có thể trùng**. Kiểm tra mã phiếu, phiên bản, tên, ngày sinh, trường và đối chiếu giấy tờ.
2. Khi có đủ căn cứ, chọn **Xác nhận khác người**. Nếu cần kiểm tra sâu hơn, chọn **Chuyển quản trị viên xác minh**.
3. Quản trị viên vào **Tổng quan → Yêu cầu xác minh trùng hồ sơ → Cập nhật danh sách trùng**. Xác nhận khác người hoặc đóng yêu cầu sau khi xác minh. Thao tác chỉ ghi nhận kết luận nội bộ. Hai phiếu vẫn được thẩm định riêng.

## Cách phát hiện

- Họ tên sau khi bỏ dấu, chuẩn hóa chữ Đ, khoảng trắng và chữ hoa giống nhau, đồng thời trùng ngày sinh.
- Cùng trường lớp 12 và ngày sinh, họ tên chuẩn hóa dài từ sáu ký tự, chênh một ký tự do thêm, bớt hoặc thay thế.
- Cùng họ tên, trường và năm sinh, ngày và tháng bị đảo.
- Không dùng số điện thoại mẫu làm tín hiệu. Quy tắc chặn trùng căn cước mẫu trong một đợt vẫn áp dụng. Không so sánh chéo đợt. Hồ sơ không có ngày sinh hoặc thiếu phiếu chi tiết không được so sánh.

Thuật toán quét hồ sơ trong đợt cho một hồ sơ đang giữ, dùng hai con trỏ kiểm tra chênh lệch một ký tự. Phần so sánh có chi phí O(n × L) với n hồ sơ và L độ dài chuỗi lớn nhất, chưa bao gồm nạp dữ liệu và đối chiếu nhật ký. Đây là quy tắc gợi ý, có thể bỏ sót hoặc báo nhầm. Không tự thay đổi FIFO, trạng thái, điểm hay kết quả.

Kết luận được lưu theo cặp mã sắp thứ tự, hai số phiên bản phiếu và sự kiện gần nhất. Hai cán bộ không ghi đè quyết định của nhau. Nếu một phiếu được sửa, phải kiểm tra lại theo phiên bản mới. Lịch sử cũ nằm trong bảng duplicate_checks của đợt. Thí sinh không được xem hồ sơ của người khác. Chỉ thử với dữ liệu giả lập.
