# V9.1.1 — xử lý ổn định luồng OCR bảng điểm trên Windows

Báo lỗi quan sát: khi cán bộ chọn/đọc JPG bảng điểm, tiến trình Visual Studio thoát với mã -1 mà không có stack trace.
Chưa có bằng chứng đủ để khẳng định nguyên nhân gốc của máy báo lỗi. Mã -1 không tự chứng minh rằng Tesseract bị lỗi.
Không thay đổi SQL Server, CSDL, tài khoản hoặc giao diện của John Thanh.

- Đọc JPG/PNG: xác minh kích thước giải mã trước khi gọi công cụ native. Giới hạn cạnh 10.000 px, 25 megapixel và 10 MB hiện hành. Nếu ảnh quá lớn, cắt riêng bảng điểm; không làm sai tọa độ OCR bằng cách tự thay ảnh gốc.
- Chỉ định tham số tạo TXT/TSV trực tiếp, không phụ thuộc các tệp configs/txt hoặc configs/tsv trong thư mục ngôn ngữ. Windows CI kiểm tra với riêng hai tệp eng/vie.traineddata.
- Hạn chế luồng OpenMP của tiến trình OCR để không chiếm toàn bộ CPU. Dọn tiến trình con với thời gian chờ hữu hạn.
- Giao diện cán bộ: đối chiếu ảnh đã chọn trong trình duyệt bằng tệp gốc; không đẩy JPG/PNG/WebP lên máy chủ lần thứ hai rồi gửi ngược. PDF/chứng từ lưu vẫn dùng luồng cũ. Vẫn phải kiểm tra đúng ảnh, đúng kích thước và đúng tọa độ.
- Bật nhật ký chẩn đoán cục bộ bằng biến `Ocr__Diagnostics=true` (mặc định tắt). Lưu ở `%LOCALAPPDATA%\TuyenSinhBTL\ocr-trace.log`; tự giới hạn khoảng 64 KiB, chỉ ghi thời gian, bước xử lý, mã thoát của công cụ. Không ghi tên tệp, đường dẫn tệp, OCR, thông tin hồ sơ hay mật khẩu.
- Kiểm thử trình duyệt với ảnh JPG chuyển từ mẫu giả lập; Windows CI chạy engine thật qua C# với chữ tiếng Việt. Không dùng tài liệu thật.

## Tái hiện trên máy Windows

Dừng các phiên web cũ, mở Terminal tại repository. Chạy:
```powershell
.\Tools\Start-OcrDiagnostic.ps1
```
Script kiểm tra đường dẫn executable, dữ liệu eng/vie, gọi OCR mẫu cục bộ trước khi thử web. Không cài phần mềm, không ghi đè cấu hình tài khoản/CSDL.
Nếu PowerShell báo chính sách thực thi, chạy script đã đọc và tin cậy bằng phiên PowerShell riêng với chính sách cấp tiến trình, không đổi chính sách toàn máy.

Khi native OCR PASS, dùng `.\Tools\Start-OcrDiagnostic.ps1 -RunWeb` để khởi động cổng 5219 với nhật ký bật trong phiên. Giữ nguyên biến cấu hình SQL Server của bạn; không dùng dữ liệu thật khi diễn tập.
Đăng nhập cán bộ, mở bảng điểm, đọc ảnh giả lập PNG/JPG. Nếu chương trình thoát, kiểm tra dòng cuối trace bằng:
```powershell
Get-Content "$env:LOCALAPPDATA\TuyenSinhBTL\ocr-trace.log" -Tail 20
```
Nếu trace dừng trước native-tool-exit, kiểm tra tiến trình/tool ngoài; nếu đã native-tool-exit-0 nhưng dừng tại suggest hoặc overlay, tập trung tầng Blazor/JS. Nếu trace chưa có gì, kiểm tra đúng phiên ứng dụng được chạy với biến chẩn đoán.
