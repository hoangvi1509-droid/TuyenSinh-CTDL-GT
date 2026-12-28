# V9.3 — Theo dõi đăng ký thí sinh

## Dùng thử

1. Chạy ứng dụng trong Visual Studio. Đăng nhập bằng tài khoản quản trị viên ở đúng đợt, vào **Tổng quan → Theo dõi đăng ký thí sinh**.
2. Dùng cửa sổ riêng tư cho thí sinh, thực hành với [danh sách mẫu V9.2](V9_2_CONTROLLED_ADMISSION.md). Dùng đúng mã của thí sinh mẫu với một số điện thoại mẫu khác, sau đó chọn lại số đúng. Xác nhận OTP mô phỏng, lưu mã tra cứu và mở lại hồ sơ.
3. Ở cửa sổ quản trị, bấm **Cập nhật lượt đăng ký** hoặc chờ tối đa 10 giây. Kiểm tra ba chỉ số về mã bị từ chối, kích hoạt thành công và mở lại hồ sơ. Số lượt cộng dồn trong khoảng đang xem.
4. Chuyển giữa **5 phút** và **15 phút**. Mở **Diễn biến và cách đọc cảnh báo** để so sánh ba khoảng 5 phút không chồng nhau và kiểm tra danh sách đã cấp mã.

## Cách xử lý

| Dấu hiệu | Cần kiểm tra |
|---|---|
| Nhiều mã hoặc số điện thoại bị từ chối | Đợt đã chọn, mã đã dùng, thời hạn và số điện thoại mẫu trong danh sách. |
| Nhiều lần xác nhận OTP bị từ chối | Phiên đang mở, thời hạn 3 phút và giới hạn 5 lần nhập sai của phiên. |
| Nhiều lượt tra cứu thất bại | Thí sinh có dùng nhầm mã kích hoạt thay cho mã tra cứu hay chọn sai đợt không? |
| Lượt bị giới hạn tốc độ | Kiểm tra giờ cao điểm, thiết bị dùng chung và hướng dẫn đợi trước khi thử lại. |

**Cảnh báo theo đợt** xuất hiện từ 5 lượt xác thực thất bại trong 300 giây gần đây. Đây là ngưỡng thử nghiệm, tính theo lượt, không xác định số người hay kết luận gian lận. Không tự khóa hồ sơ. Giới hạn tốc độ của V9.2 vẫn áp dụng.

**Toàn cổng** hiển thị riêng lượt HTTP 429 ở ba đường dẫn dành cho thí sinh và lượt xác nhận không có phiên OTP hợp lệ. Các yêu cầu này chưa có đợt đã xác định. Nhắc kiểm tra khi có ít nhất một lần giới hạn tốc độ hoặc 5 lượt OTP thiếu phiên trong 5 phút. Mã OTP sai của phiên đang còn hiệu lực được tính vào đợt của phiên do máy chủ cấp.

## Thiết kế và giới hạn

- Mỗi đợt có hoạt động dùng mảng vòng 900 ô, mỗi ô chứa tổng số theo loại trong một giây. Chỉ ghi mã đợt do máy chủ xác định. Một mảng riêng theo dõi sự kiện chưa gắn được với đợt. Sau khi xác định mảng, cập nhật một ô là O(1). Việc tìm đợt trong danh sách là O(k) với k là số mảng đang giữ. Khi đọc, cộng các ô trong khoảng thời gian cần xem, tối đa 900 ô mỗi mảng. Mảng đợt không hoạt động 15 phút được thu hồi khi thêm đợt mới.
- Bộ đếm trong RAM của từng tiến trình không chứa IP, CCCD, số điện thoại, mã mời, OTP hay mã tra cứu. Khởi động lại ứng dụng làm các bộ đếm về 0. Đặt lại kho demo không xóa ngay các lượt truy cập còn trong cửa sổ thời gian. Không thay đổi lược đồ SQL.
- Chỉ quản trị viên có phiên hợp lệ được xem số liệu của đợt đang đăng nhập cùng tổng chưa gắn đợt. Không gộp lỗi CSDL, hết chỗ phiên, đợt đóng, yêu cầu sai CSRF hoặc đăng nhập cán bộ vào số lần nhập sai.
- Vẫn dùng dữ liệu giả lập, OTP trên màn hình và danh sách đã duyệt. Không kết nối dịch vụ SMS hoặc đối soát căn cước thật.
