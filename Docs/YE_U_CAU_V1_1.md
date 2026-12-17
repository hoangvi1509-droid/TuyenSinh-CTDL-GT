# Bổ sung yêu cầu V1.1

## 1. Phiếu đăng ký dự thi
Mã, họ tên mẫu, ngày sinh, trường THPT, nhóm dự thi, ba điểm, diện ưu tiên, điện thoại mô phỏng. Kiểm tra mã trùng, điểm 0–10, ngày hợp lệ, nhóm và số mẫu. Không tự coi đây là mẫu chính thức.

## 2. Xác thực hai bước qua điện thoại (mô phỏng)
Tài khoản mẫu/mật khẩu công khai → sinh OTP ngẫu nhiên sáu số → hộp SMS demo → xác nhận mã → tiêu thụ xác thực khi nộp phiếu. Liên kết mã với ID và số điện thoại. Hết hạn, sai mã, sai ID/điện thoại không cho nộp. Không gửi SMS; không có đăng nhập hoặc kiểm soát truy cập thật. Không ghi bí mật vào log/export.

## 3. Đối chiếu
Học bạ: mã liên kết mẫu, họ tên, ngày sinh, trường, ba điểm. Chứng nhận ưu tiên: mã liên kết mẫu, họ tên, ngày sinh, diện ưu tiên và số giấy không trống. Mã hồ sơ là mã liên kết trong bài mô phỏng, không giả định học bạ thật có mã hồ sơ tuyển sinh. Kiểm tra độ khớp dữ liệu, không kiểm tra tính xác thực văn bản. Bảng từng trường hiển thị phiếu khai, giấy tờ và khớp/không khớp. Sau khi ghi kết quả, FIFO lấy hồ sơ tiếp theo. Hồ sơ thiếu/sai không xếp hạng; sửa và xác thực lại đưa về hàng chờ.

## Phân công bổ sung đề xuất (chưa phê duyệt)
- Lò Khánh Toàn: Hash Table, kiểm tra trùng mã và phối hợp kiểm tra đầu vào.
- Nguyễn Ngọc Thành Thắng: hàng đợi kiểm tra, trạng thái cần bổ sung và đối chiếu học bạ/chứng nhận.
- Đỗ Hùng Phong: Graph/BFS và quy trình xác thực → nộp → kiểm tra → bổ sung; OTP là nội dung nghiệp vụ mở rộng, không phải CTDL chính.
- Vi Văn Quyến: kiểm thử tích hợp 3 chức năng, bảo toàn trạng thái, thực nghiệm; giữ phần sắp xếp/thống kê.
- Các thành viên khác: giữ nhiệm vụ đề xuất V1.0.

## Nghiệm thu cần chạy
10 phương thức mới kiểm tra mật khẩu, ràng buộc mã/điện thoại, hết hạn và gửi lại, giới hạn thử, bắt buộc OTP, khớp toàn bộ, sai điểm và bổ sung, thiếu giấy, chuẩn hóa, ngày không hợp lệ. 12 test cũ giữ nguyên. Chưa thực thi do thiếu SDK. UI cần kiểm tra bằng Blazor thật. Không khẳng định đã nghiệm thu.
