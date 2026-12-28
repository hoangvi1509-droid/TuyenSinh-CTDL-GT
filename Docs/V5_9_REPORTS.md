# V5.9 · Thống kê thẩm định theo đợt

## Mở bản mới trên Visual Studio

Nếu đã có bản clone, lưu hoặc commit phần làm dở trước khi đổi nhánh. Mở Terminal trong thư mục dự án và chạy hai lệnh sau.

```powershell
git fetch origin
git switch feature/v59-reporting
```

Nếu nhánh này đã có ở máy, chạy thêm `git pull --ff-only`. Mở **TuyenSinh.sln**, chọn **TuyenSinh.Web** làm dự án khởi động và nhấn **F5**. Giữ cấu hình SQL Server của nhóm nếu đang dùng. Mặc định ứng dụng chạy với SQLite khi chưa cấu hình. Sao lưu cơ sở dữ liệu demo trước khi nâng cấp từ V5.7 trở về trước.

## Cách sử dụng

1. Đăng nhập cán bộ hoặc quản trị viên và chọn đợt cần xem. Mở **Thống kê**.
2. Đọc bốn số đầu trang, biểu đồ trạng thái và các mục thường chưa khớp. **Cập nhật thống kê** lấy bản lưu mới nhất. Truy vấn khoảng điểm vẫn nằm ngay bên dưới.
3. Quản trị viên bấm **Xuất Excel**. Tên tệp có mã đợt và phiên bản kho. Nếu tài khoản khác vừa ghi kết quả hoặc sửa lịch, bấm **Cập nhật thống kê** rồi xuất lại. Thay đổi chưa lưu phải được xử lý trước khi xuất.

| Trang tính | Nội dung | Cách kiểm tra |
| --- | --- | --- |
| Tổng hợp | Đợt, giờ Việt Nam, phiên bản, số hồ sơ và lượt xử lý | Tổng bốn trạng thái bằng tổng hồ sơ |
| Lỗi theo mục | Mã mục, nhãn và số dòng chưa khớp trong tất cả lần thẩm định | Lỗi đã được sửa vẫn có trong lịch sử. Mục không có mã chuẩn được gộp vào nhóm cũ |
| Hồ sơ | Mã, phiên bản phiếu hiện tại, trạng thái, số lần thẩm định, số vấn đề lần gần nhất | Ô trống nghĩa là chưa thẩm định. Số 0 nghĩa là lần gần nhất không có mục sai |

## Ví dụ tự kiểm tra

Trong một đợt trống, nộp mẫu A và B. Kiểm tra mỗi hồ sơ một lần. A khớp và B có 4 mục cần xử lý. Sau đó B sửa 2 mục, nộp lại và được thẩm định lần nữa với 2 mục còn sai.

| Chỉ tiêu | Sau vòng đầu | Sau khi kiểm tra lại B |
| --- | ---: | ---: |
| Tổng hồ sơ | 2 | 2 |
| Hồ sơ từng thẩm định | 2 | 2 |
| Lượt thẩm định | 2 | 3 |
| Lượt thẩm định lại | 0 | 1 |
| Dòng chưa khớp cộng dồn | 4 | 6 |
| Hồ sơ đang cần bổ sung | 1 | 1 |

Một mã hồ sơ chỉ tính một lần trong tổng số hồ sơ. Lượt thẩm định lại bằng số lượt thẩm định trừ số mã từng được thẩm định. Mỗi lần kiểm tra đều được tính, kể cả khi chỉ bổ sung giấy tờ và giữ nguyên phiên bản phiếu.

## Phạm vi và kiểm thử

- Cùng cơ chế cho SQL Server và SQLite. Máy chủ kiểm tra vai trò, đợt của phiên và phiên bản trước khi trả tệp. Báo cáo không chứa các trường họ tên, số điện thoại, mã tra cứu, ghi chú hoặc nội dung chứng từ. Vẫn có mã hồ sơ và tên đợt nên cần quản lý tệp như dữ liệu nội bộ. Chỉ dùng dữ liệu giả.
- Phần tổng hợp nằm trong dịch vụ web. Với danh mục trường cố định, chi phí trung bình là O(n + r + m + k log k) cho n hồ sơ, r lượt, m dòng đối chiếu và k nhóm lỗi. Tra cứu số lần theo mã dùng bảng băm trong lớp báo cáo. Cấu trúc tự cài đặt của học phần vẫn nằm trong Core. Kết quả chỉ phản ánh lịch sử có trong kho.
- Bộ kiểm thử gồm số liệu sau khi sửa lỗi, kho trống, quyền xuất và tình huống bản lưu thay đổi. Kịch bản trình duyệt thêm một hồ sơ ngoài A và B để kiểm tra kết quả 3 hồ sơ, 5 lượt, 2 lượt kiểm tra lại, rồi tải và đọc cả ba trang tính. Đợt thứ hai chỉ có một hồ sơ đang chờ.
- Tệp được tạo trong bộ nhớ bằng ZipArchive và XmlWriter. Các trường văn bản là ô văn bản, không có công thức, macro hay liên kết ngoài.

## Lộ trình đề xuất

| Phiên bản | Mục tiêu | Tiêu chí nghiệm thu |
| --- | --- | --- |
| V6.0 | Phân công song song theo thứ tự FIFO | Hai cán bộ giữ hai hồ sơ khác nhau. Hết hạn hoặc mất kết nối thì trả đúng hồ sơ. Hai kết quả không ghi đè nhau |
| V6.1 | Cảnh báo có thể trùng hồ sơ | Giữ kiểm tra trùng căn cước trong đợt. Thêm cảnh báo theo nhiều trường, nêu lý do và để cán bộ xác nhận. Không tự gộp hoặc từ chối khác đợt |
| V6.2 | Phân quyền theo đợt, nhật ký thay đổi và xuất báo cáo | Cán bộ chỉ xem đợt được giao. Có thể truy vết ai tải báo cáo và ai đổi thời hạn |
| V6.3 | Kênh xác thực thử nghiệm và khôi phục dữ liệu | Thí sinh vẫn không cần tài khoản. Thử OTP hết hạn, giới hạn gửi lại, chống dùng lại và phục hồi toàn bộ đợt trên kho riêng |
