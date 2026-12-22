# V5.8 · Nhận hồ sơ theo đợt

> Từ V6.2, quản trị viên cấp quyền riêng cho cán bộ ở các đợt ngoài Đợt mặc định. Xem [hướng dẫn phân quyền](V6_2_ACCESS.md).

## Thử với hai đợt

1. Đăng nhập quản trị viên. Ở trang Tổng quan mở **Quản lý đợt tuyển sinh**, chọn **Tạo đợt mới**. Đặt tên “Đợt 2”, chọn giờ mở trước hiện tại và giờ kết thúc sau hiện tại, bấm **Lưu đợt**.
2. Dùng cửa sổ riêng tư mở cổng thí sinh. Chọn **Đợt 2**, bắt đầu đăng ký và lưu cả tên đợt lẫn mã tra cứu bí mật. Dùng hồ sơ mẫu A để thử nộp. Khi tra cứu, chọn đúng đợt đã nộp.
3. Cấp quyền cho cán bộ tại Tổng quan, sau đó đăng nhập cán bộ ở **Đợt 2**. Trong **Thẩm định**, nhận hồ sơ đầu hàng. So sánh với hàng chờ của **Đợt mặc định** sau khi đăng xuất và chọn lại đợt.
4. Quản trị viên chọn **Tạm đóng**. Cả trang đăng ký đã mở từ trước cũng không tạo được phiếu mới. Tra cứu, bổ sung theo yêu cầu và thẩm định hồ sơ đã nộp vẫn hoạt động. **Bật nhận theo lịch** vẫn tuân theo hai mốc giờ.

## Quy ước

- Tính theo giờ Việt Nam (UTC+7). Được nộp từ đúng giờ mở đến trước giờ kết thúc. Trạng thái hiển thị phản ánh lần tải gần nhất. Máy chủ kiểm tra lại trong giao dịch cấp mã và ghi hồ sơ mới. Tạo mã hoặc lưu nháp không giữ chỗ.
- Đợt mặc định dùng các bảng cũ và mở sẵn đến đầu năm 2100 UTC để tương thích dữ liệu thử. Có thể đổi lịch và tên. Các đợt mới bắt đầu trống. Lưu lịch kiểm tra phiên bản để tránh ghi đè thay đổi của quản trị viên khác.
- Tài khoản cán bộ và quản trị viên dùng chung giữa các đợt. Phiên gắn với một đợt. Muốn chuyển đợt, đăng xuất và chọn lại. Từ V6.2, cán bộ cần quyền theo đợt.
- Cùng một cơ sở dữ liệu chứa danh mục admission_intakes. Máy chủ cấp mã số, tạo nhóm bảng riêng cho từng đợt trong giao dịch, kể cả FIFO, chứng từ, căn cứ và lịch sử. Không đưa tên do người dùng nhập vào định danh SQL. Khi thêm bảng mới cần cập nhật danh sách tên trong AdmissionsIntakes.cs và thử cả hai hệ lưu trữ.
- Sao lưu toàn bộ cơ sở dữ liệu trước khi nâng cấp. JSON của một đợt chỉ chứa trạng thái nghiệp vụ. Công cụ nhập fixture nghiệm thu SQLite sang SQL Server chỉ dành cho dữ liệu thử của đợt mặc định và từ chối nguồn nhiều đợt để tránh bỏ sót.
- Đây là mô phỏng cục bộ. Chỉ dùng dữ liệu giả. Cần thiết kế phân quyền từng đợt, kiểm thử tải và lập phương án chuyển sang khóa đợt trong các bảng nghiệp vụ trước khi cân nhắc triển khai rộng.
