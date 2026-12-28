# V6.2 · Phân quyền theo đợt và kiểm tra nhật ký

## Mở bản mới

Lưu phần làm dở của nhóm. Dừng ứng dụng cũ, sao lưu toàn bộ cơ sở dữ liệu demo và không chạy hai phiên bản trên cùng kho. Trong Terminal của Visual Studio ở thư mục đã clone, chạy

```powershell
git fetch origin
git switch feature/v62-intake-access
```

Nếu máy đã có nhánh này, chạy thêm `git pull --ff-only`. Mở TuyenSinh.sln, chọn TuyenSinh.Web làm dự án khởi động, nhấn F5. Giữ thiết lập SQL Server của nhóm. Máy chưa cấu hình dùng SQLite. Tài khoản mẫu được liệt kê trong README.

## Thử trong hai cửa sổ riêng biệt

1. Quản trị viên mở **Tổng quan → Quản lý đợt tuyển sinh**, tạo đợt mới. Dùng cửa sổ riêng tư đăng nhập cán bộ ở đợt mới để kiểm tra việc từ chối khi chưa được cấp quyền.
2. Tại **Tổng quan → Phân quyền và nhật ký theo đợt**, chọn đúng tên đợt, bấm **Cấp quyền** cạnh canbo hoặc canbo2. Cho cán bộ đăng nhập lại. Nếu vừa thay đổi ở máy khác, bấm **Cập nhật phân quyền**.
3. Cán bộ nhận một hồ sơ đang chờ. Quản trị viên chọn **Thu hồi quyền**, đọc cảnh báo và xác nhận. Hồ sơ được nhả trong cùng giao dịch. Phiên cán bộ ở đợt khác không bị thu hồi. Cấp lại quyền không khôi phục cookie cũ.
4. Quản trị viên mở **Thống kê → Xuất Excel** rồi trở lại **Tổng quan** để xem nhật ký. Có thể lọc một đợt hoặc chọn xem tất cả. Kiểm tra cả thao tác cấp quyền, thu hồi và sửa lịch.
5. Thử thêm [hai cán bộ làm việc cùng lúc](V6_0_PARALLEL.md) và [đối chiếu hồ sơ có thể trùng](V6_1_DUPLICATES.md).

## Quy ước của bản thử nghiệm

- Hai cán bộ mẫu có sẵn quyền ở Đợt mặc định. Những đợt khác, kể cả đợt cũ nâng cấp từ trước V6.2, cần quản trị viên cấp quyền lần đầu. Quyền đã cài được giữ khi mở lại kho. Quy tắc này thay thế cách chia sẻ tài khoản giữa các đợt ở V5.8. Quản trị viên quản lý mọi đợt. Thí sinh không cần tài khoản.
- Máy chủ kiểm tra phiên bản quyền khi đăng nhập và khi kiểm tra phiên cán bộ. Thu hồi có hiệu lực trong kho ngay khi giao dịch hoàn tất. Giao diện Blazor đang mở xác thực lại khoảng 5 giây một lần. Nội dung thẩm định chưa ghi có thể mất. Không thể thu hồi bản đã tải về máy.
- Bảng intake_permissions lưu quyền theo đợt và tài khoản. Bảng intake_events ghi người thực hiện, thời gian, đợt, thao tác và mô tả. Giao diện hiển thị 50 sự kiện mới nhất theo giờ Việt Nam. Nhật ký ghi lúc máy chủ chuẩn bị bản Excel, JSON hoặc chứng từ cho cán bộ. Không xác nhận người nhận đã lưu tệp. Không lưu mã tra cứu, OTP hoặc nội dung chứng từ trong nhật ký này.
- Công cụ nhập fixture nghiệm thu không thay thế sao lưu. Bản JSON của Core không chứa tệp đính kèm, phân quyền và nhật ký quản trị. Dùng quy trình sao lưu và phục hồi của toàn bộ cơ sở dữ liệu. Chỉ dùng hồ sơ giả lập, tài khoản demo và OTP mô phỏng. Chưa kiểm thử đa máy chủ hay tải kỳ tuyển sinh thật.

## Đề xuất sau V6.2

| Ưu tiên | Bản đề xuất | Vấn đề và cách giải quyết | Tiêu chí thử |
| --- | --- | --- | --- |
| Khẩn cấp | V6.3 | Mất mạng hoặc bấm nộp hai lần. Gắn mã yêu cầu cho lần nộp, trả lại đúng biên nhận khi gửi lại. Lưu nháp của cán bộ theo phiên bản và quyền giữ. | Ngắt mạng ngay sau khi máy chủ ghi. Kết nối lại vẫn có một mã phiếu, một vị trí FIFO và không nhân đôi kết quả. Người bị thu hồi quyền không thể lấy lại nháp. |
| Dễ dùng | V6.4 | Thí sinh chụp học bạ. Kiểm tra mờ, chói, thiếu trang trước khi gửi. Đề xuất điền điểm bằng OCR, bấm vào một ô để xem phần ảnh gốc. | Thử ảnh nghiêng, mờ và số 8,4 dễ nhầm với 8,1. Không tự nộp. Đánh dấu mọi ô chưa được thí sinh xác nhận. |
| Dễ dùng | V6.5 | Một đường dẫn bổ sung sau xác thực. Mở đúng mục cán bộ yêu cầu, giữ nội dung khác và hiện thay đổi trước khi gửi. | Mẫu B có bốn vấn đề. Sửa hai vấn đề và giữ nguyên hai mục chưa giải quyết. Không lộ mã bí mật trong đường dẫn. |
| Trước thí điểm | V6.6 | Tài khoản cán bộ cá nhân, xác thực nhiều lớp, OTP thí sinh qua môi trường thử nghiệm, sao lưu tự động và diễn tập khôi phục. | Không dùng tài khoản chia sẻ. Thử mã hết hạn, dùng lại, mất điện thoại và phục hồi cả tệp, quyền, liên kết, lịch sử trên kho tách biệt. |
| Trước mở rộng | V6.7 | Tách thay đổi theo hồ sơ, giảm khóa toàn kho và đo tải nhiều cán bộ. Cảnh báo hồ sơ sắp quá hạn. | Đo độ trễ p95, số lần xung đột, thời gian chờ và bộ nhớ trên 10.000–100.000 phiếu mẫu. Kiểm tra bất biến FIFO và bảo toàn lịch sử. |
