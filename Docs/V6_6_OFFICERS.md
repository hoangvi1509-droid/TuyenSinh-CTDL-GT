# V6.6 · Tài khoản riêng của cán bộ

Thí sinh vẫn dùng cổng tra cứu. Mã OTP nộp phiếu vẫn là mô phỏng. Tài khoản cán bộ riêng dùng mật khẩu và mã TOTP do ứng dụng xác thực trên điện thoại tạo. Bản này dùng dữ liệu giả lập trên máy cục bộ.

## Thử với hai cửa sổ

1. Mở quản trị và vào **Phân quyền và nhật ký theo đợt**. Chọn đợt, nhập ví dụ `cb.linh`, bấm **Tạo mã mời**. Chuyển riêng tên và mã một lần cho người được mời rồi ẩn mã. Tạo lại cho cùng tên chưa kích hoạt sẽ hủy mã cũ.
2. Trong cửa sổ riêng tư chưa đăng nhập, vào **Đăng nhập cán bộ → Kích hoạt tài khoản được mời**. Nhập tên và mã trong 15 phút. Thêm khóa vào ứng dụng xác thực bằng chế độ theo thời gian, SHA-1, 6 chữ số, chu kỳ 30 giây. Hoàn thành trong vòng 5 phút và trước khi lời mời hết hạn. Đặt mật khẩu riêng từ 12 ký tự, nhập mã trên điện thoại rồi kích hoạt.
3. Đợi mã tiếp theo. Đăng nhập vào đúng đợt. Nếu thử lại sau khi kích hoạt lỗi, dùng khóa của lần thiết lập mới nhất. Giữ giờ điện thoại tự động. Mã đã dùng không được dùng lại, kể cả sau khi khởi động lại máy chủ.
4. Quản trị chọn **Cập nhật phân quyền**. Chỉ đợt được mời có quyền mặc định. Cấp thêm đợt khi cần. **Kết thúc phiên** ngắt phiên đang chọn trên máy chủ này. **Thu hồi quyền** chặn đăng nhập vào đợt và hủy các phiên liên quan. Cả hai thao tác đều nhả hồ sơ và xóa nháp thuộc lượt giữ tương ứng. Phiên thí sinh không xuất hiện trong danh sách.

## Tách tài khoản mẫu khỏi tài khoản riêng

Mặc định giữ ba tài khoản mẫu để chạy kịch bản lớp học. Chỉ thử trên kho giả lập. Ai biết mật khẩu mẫu quản trị cũng có quyền cấp lời mời. Muốn tắt các tài khoản mẫu, trước hết sao lưu kho thử và bảo đảm có thể khôi phục cả kho khóa ASP.NET Core Data Protection của đúng tài khoản hệ điều hành chạy web.

- Với kho thử riêng, dừng các tiến trình web. Đặt biến môi trường `TUYENSINH_ADMIN_ACTIVATION` bằng chuỗi ngẫu nhiên bí mật dài 32–128 ký tự trong môi trường khởi động ứng dụng. Tránh ghi vào kho mã, tệp chia sẻ, lịch sử lệnh, log hoặc ảnh chụp.
- Khởi động lại. Cả ba tài khoản mẫu bị vô hiệu hóa ngay khi tạo lời mời quản trị. Tại trang kích hoạt, dùng tên `admin` cùng mã khởi tạo. Nếu chưa kích hoạt và mã hết hạn, có thể thay biến và khởi động lại. Sau khi kích hoạt, xóa biến khỏi môi trường và thử đăng nhập lại. Trạng thái tắt tài khoản mẫu được giữ trong cơ sở dữ liệu. Không dùng biến để đặt lại quản trị đã kích hoạt.
- Chỉ chạy một tiến trình web cho cùng kho mô phỏng. Phiên lưu trong bộ nhớ máy chủ, hết hạn sau 30 phút và bị hủy khi khởi động lại. Bản này chưa có khôi phục khi mất điện thoại. Mất khóa Data Protection có thể làm mất khả năng đăng nhập. Không chuyển tài khoản qua công cụ nhập dữ liệu mẫu.

## Kiểm tra

OfficerAccountTests kiểm tra lời mời hết hạn, cấp lại, cấm ghi đè, đăng nhập hai yếu tố, chống dùng lại mã sau khởi động, phân đợt và kết thúc phiên. Kịch bản trình duyệt trong Tools/check_reconnect_browser.py dùng tài khoản thử tạm thời và mô phỏng ứng dụng điện thoại. Không gửi SMS.
