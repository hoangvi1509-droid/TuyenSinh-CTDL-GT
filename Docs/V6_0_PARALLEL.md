# V6.0 · Hai cán bộ cùng thẩm định

Mở hai trình duyệt hoặc hai hồ sơ trình duyệt độc lập. Đăng nhập bằng canbo và canbo2, chọn cùng đợt có ít nhất hai phiếu đang chờ. Trong mỗi cửa sổ, chọn **Thẩm định → Nhận hồ sơ tiếp theo**. Xem mã đang giữ ở đầu trang. Để cán bộ thứ hai ghi kết quả trước, sau đó cán bộ thứ nhất ghi. Kiểm tra cả hai kết quả trong nhật ký.

- Hàng đợi vòng trong Core vẫn giữ thứ tự tiếp nhận. Máy chủ duyệt từ đầu đến hồ sơ trống đầu tiên. Một tài khoản chỉ giữ một hồ sơ trong mỗi đợt. Hai tài khoản không thể giữ cùng một phiếu. Cán bộ không tự chọn hồ sơ ở cuối hàng.
- Nhả hồ sơ giữ nguyên vị trí. Quyền giữ có hiệu lực 5 phút, có thể gia hạn. Khi mất mạng ngắn, quay lại đúng tab. Đóng tab hoặc mất mạng lâu, quyền sẽ hết hạn. Cập nhật phân công để lấy tình trạng mới nhất. Thao tác chưa ghi trong tab đã đóng không tự khôi phục.
- Khi hoàn tất, máy chủ kiểm tra tài khoản, phiên, mã giữ, hạn, mã hồ sơ và phiên bản phiếu. Giao dịch đọc bản mới nhất nên lượt khác có thể ghi trước. Chỉnh sửa nghiệp vụ thông thường làm tăng mốc phiên bản tối thiểu và cần cập nhật lại. Ghi kết quả ở giữa hàng dùng Remove O(n), đầu hàng dùng Dequeue O(1). Tìm hồ sơ trống mất O(n × h) với n hồ sơ chờ và h lượt đang giữ. Cấu hình demo chỉ có ba tài khoản nghiệp vụ.
- Sao lưu cơ sở dữ liệu trước khi nâng cấp và dừng bản cũ. Khi mở từng đợt, giao dịch chuyển lượt giữ cũ từ review_hold sang review_assignments. Dữ liệu nghiệp vụ được giữ nguyên. Không chạy hai phiên bản phần mềm trên cùng kho. Đây là mô phỏng trên máy cục bộ. Chưa kiểm thử tải thực tế.
