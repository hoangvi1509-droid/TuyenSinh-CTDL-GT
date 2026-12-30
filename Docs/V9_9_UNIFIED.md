# V9.9 — Giao diện gốc, chức năng V9.8

## Giao diện

Giao diện là bản gốc ở nhánh `main` (John Thanh). `site.css` và `ui-v43.js` giữ nguyên từng byte. Mọi chức năng V9.8 được đặt vào các màn hình có sẵn; phần CSS nối thêm chỉ nằm trong `wwwroot/v98.css`.

| Chức năng V9.8 | Nằm ở đâu |
|---|---|
| Cấp mã kích hoạt, hỗ trợ lấy lại tài khoản, phân quyền theo đợt, quản lý đợt, theo dõi đăng ký | **Tài khoản & đợt** (quản trị viên, thay mục Tài khoản cũ) |
| Nhận hồ sơ, đối chiếu bộ ảnh, căn cứ, cảnh báo, duyệt cấp hai | **Kiểm tra hồ sơ** |
| Tìm tên gần đúng, hồ sơ trùng, in / lưu PDF | **Hồ sơ** |
| Yêu cầu xem lại (phúc tra) | **Tiến độ** |
| Bảng điều hành, hàng chờ, báo cáo Excel, in hàng loạt | **Thống kê** |
| Thử tải 10.000–100.000 hồ sơ | **Thử tải** (mục mới) |
| Đợt đang chọn | Nhãn trên thanh đầu trang |
| Đổi mật khẩu, thiết bị đăng nhập, sửa theo yêu cầu, điểm học kỳ, tải nhiều tệp | Trang hồ sơ của thí sinh |

Khi chỉ có một đợt tuyển sinh, trang đăng nhập không hiện ô chọn đợt. Mã xác thực 6 số nằm trong dòng "Tài khoản có mã xác thực trên điện thoại"; tài khoản mẫu không cần mở.

Backend/nghiệp vụ (V9.8) và frontend (John Thanh) được làm song song nên có chỗ mỗi bên một quy tắc. Bản này chọn một quy tắc duy nhất cho mỗi chỗ và áp dụng ở cả giao diện, máy chủ, kho dữ liệu, kiểm thử.

## Quy tắc đã chốt

| Vấn đề | Backend V9.8 | Frontend | Bản thống nhất |
|---|---|---|---|
| Điểm xét tuyển | Toán + Lí + Hóa lớp 12 | Theo tổ hợp, trung bình 3 năm, cộng ưu tiên | Theo tổ hợp. Máy chủ tự tính từ phiếu, không nhận điểm từ trình duyệt |
| Nhóm xếp hạng | Thí sinh chọn Nhóm A/B/C | Chính là tổ hợp | Tổ hợp (A00, A01, B00, C00, D01). Nhóm A/B/C chỉ còn cho hồ sơ cũ |
| Khu vực ưu tiên, tổ hợp | Ô nhập tự do | Danh sách chọn | Danh sách chọn; phiếu mới sai danh sách bị từ chối, dữ liệu cũ vẫn mở được |
| Danh sách kiểm tra phiếu | Nhắc thiếu Toán/Lí/Hóa lớp 12 | Không có | Nhắc đúng môn của tổ hợp, ở cả 3 lớp |
| Tài khoản thí sinh | Mã kích hoạt, mã tra cứu, khôi phục | Trang `/register` riêng | Theo V9.8. Không dùng `/register` |
| Tài khoản cán bộ | Thư mời, mã trên điện thoại, quyền theo đợt | Tab Tài khoản | Theo V9.8 |
| Mật khẩu trước OTP khi cán bộ nhập phiếu | `Demo@12345` dùng chung | Mật khẩu của chính cán bộ | Mật khẩu của chính cán bộ |
| OTP của thí sinh | Theo phiên hồ sơ | Nhập lại mật khẩu | Theo phiên hồ sơ, vì hồ sơ cũ mở bằng mã tra cứu không có mật khẩu |
| Trang học CTDL&GT | Có | Đã bỏ | Bỏ. Phần thử tải hồ sơ của V7.9 giữ lại ở mục **Thử tải** |
| Sáng/tối | Mặc định sáng | Theo thiết bị | Theo thiết bị, có nút đổi tay |
| AI đọc học bạ | Đám mây, tắt mặc định, xem trước rồi chọn | Claude, Ollama, Tesseract, điền thẳng | Có cả ba, điền thẳng vào bảng và tô đỏ ô chưa chắc như giao diện gốc. Chọn từng ô trước khi điền: dùng mục "Điền điểm học kỳ và cả năm từ ảnh học bạ". Đám mây vẫn tắt mặc định |
| Ô điểm tô đỏ | Theo vị trí từng ô | Theo giá trị, lấy mức thấp nhất | Theo vị trí từng ô |

## Dữ liệu cũ

- Hồ sơ Nhóm A/B/C của mẫu V1.0 giữ nguyên nhóm và điểm.
- Hồ sơ có phiếu 2026 được tính lại điểm và tổ hợp khi mở kho; trạng thái, kết quả kiểm tra và lần nộp không đổi. **Thứ hạng của các hồ sơ này có thể khác trước.**
- SQL Server: kho lưu theo công thức cũ vẫn mở được, vì hai bản đối chiếu cùng được tính lại trước khi so.
- Phiếu nháp cũ có nhóm A/B/C vẫn mở được.

## AI đọc ảnh học bạ

- **Trên máy:** cài Ollama, chạy `ollama pull qwen2.5vl:7b`. Đổi mô hình bằng `Ai:LocalModel` (đặt `off` để tắt), đổi địa chỉ bằng `Ai:OllamaUrl`; chỉ chấp nhận địa chỉ trên chính máy này.
- **Đám mây:** cần đủ `Ai:EnableCloudPractice=true`, `Ai:Model`, API key và ô đồng ý cho từng ảnh.
- **Tesseract:** tự tìm ở `Ocr:Tesseract`, PATH, rồi `C:\Program Files\Tesseract-OCR`. Gói tiếng Việt đi kèm trong `TuyenSinh.Web/tessdata`.
