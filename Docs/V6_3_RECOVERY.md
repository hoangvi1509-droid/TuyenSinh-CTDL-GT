# V6.3 · Biên nhận và khôi phục khi gián đoạn

## Thí sinh

Sau khi nộp phiếu hoặc bổ sung chứng từ, mở **Tiến độ hồ sơ** và kiểm tra số biên nhận BN, giờ Việt Nam và phiên bản phiếu. Nếu kết nối đứt ngay sau khi bấm nộp, hãy vào lại bằng đúng đợt và mã tra cứu bí mật, sau đó kiểm tra biên nhận gần nhất. Mã BN dùng để đối chiếu, không đăng nhập được. Nếu chưa có biên nhận của lần vừa gửi, kiểm tra bản nháp và xác thực lại khi cần. Hệ thống không gửi tự động khi ngoại tuyến.

Một yêu cầu có mã riêng. Phiếu, vị trí trong hàng chờ và biên nhận ghi trong cùng giao dịch. Khi máy chủ nhận lại đúng mã và nội dung, máy chủ trả lại biên nhận đã ghi. Cùng mã nhưng khác nội dung bị từ chối. Lần bổ sung thực sự có mã mới. Phiếu cũ trước V6.3 không tự sinh biên nhận.

## Cán bộ

1. Vào Thẩm định, nhận một phiếu chi tiết. Nhập số liệu đối chiếu hoặc ghi chú và rời ô.
2. Nháp được kiểm tra mỗi 3 giây khi đang ở màn hình thẩm định. Có thể bấm **Lưu nháp thẩm định** và kiểm tra giờ lưu trước khi tải lại.
3. Tải lại cùng tab khi phiên và quyền giữ còn hiệu lực. Kiểm tra ghi chú được khôi phục. Phải xác nhận lại các mục cần kiểm tra thủ công, xem lại kết quả và chọn lại căn cứ. Chưa bấm ghi kết quả thì chưa có kết luận.

Mã khôi phục do máy chủ sinh và được đặt trong sessionStorage của tab. Không lưu thông tin khai báo hoặc OTP vào bộ nhớ này. Mỗi lần khôi phục đổi mã giữ và mã khôi phục. Việc sao chép tab có thể chép cả sessionStorage, nhưng chỉ lượt khôi phục hợp lệ đầu tiên có hiệu lực. Đóng tab, đăng xuất, hết hạn, đổi tài khoản hay bị thu hồi quyền đều có thể làm mất khả năng khôi phục. Nháp gắn với lượt giữ và bị xóa khi lượt đó bị xóa. Dữ liệu chưa đồng bộ đến máy chủ có thể mất. Đăng nhập lại sau khi máy chủ khởi động lại không khôi phục nháp cán bộ. Chỉ dùng dữ liệu mô phỏng.
