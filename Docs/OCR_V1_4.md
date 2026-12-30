# V1.4 – OCR hỗ trợ nhập chứng từ và đối chiếu

## Cài đặt
- Chạy ứng dụng Blazor trên máy cá nhân (localhost), chỉ dùng hồ sơ giả lập hoặc đã ẩn danh. Không triển khai công khai: chưa có phân quyền và bảo mật dữ liệu thật.
- Cài .NET 8 SDK, Visual Studio 2022 như trước. Cài Tesseract OCR 5.x. Từ V5.3, gói `vie` và `eng` đi kèm dự án (`TuyenSinh.Web/tessdata`; đổi bằng `Ocr__TessData`) và ứng dụng tự tìm Tesseract trong PATH hoặc `C:\Program Files\Tesseract-OCR`. Nếu vừa sửa PATH thì mở lại Visual Studio.
- Để đọc PDF ảnh, cài Poppler có `pdftoppm`, thêm vào PATH, kiểm tra `pdftoppm -v`. Nếu chỉ đọc PNG/JPG/WebP thì không cần Poppler. Có thể đặt biến môi trường `Ocr__Tesseract` và `Ocr__PdfToPpm` là đường dẫn đầy đủ tới các executable trên máy chủ; không lấy đường dẫn từ người dùng Web. Không tự tải phần mềm khi chạy.
- Khi thiếu công cụ, giao diện vẫn cho nhập/dán văn bản thủ công và chạy bộ gợi ý; các nghiệp vụ V1.3 không phụ thuộc OCR.

## Demo
1. Tổng quan → Bắt đầu phiên trống → Phiếu đăng ký → Điền phiếu mẫu → xác thực mật khẩu `Demo@12345` và OTP → Nộp phiếu.
2. Kiểm tra FIFO → Có học bạ mẫu → OCR bìa học bạ. Chọn `Data/OcrDemo/Bia_hoc_ba_gia_lap.png` (ảnh được tạo mới hoàn toàn, không chứa dữ liệu cá nhân thật). Nhấn Đọc OCR. Nếu chưa cài Tesseract có thể dán văn bản mẫu bên dưới.
3. Rà soát văn bản OCR; tạo gợi ý. Chọn từng dòng đã kiểm tra rồi nhấn Áp dụng. Không tự bật các cờ đã xem hoặc đã rà soát. So sánh với phiếu bằng chức năng Xem đối chiếu; kết quả chỉ được ghi khi cán bộ chọn Ghi kết quả kiểm tra.
4. Bảng lớp 10/11: chọn kiểu cả năm; sửa văn bản OCR về đúng dạng `Toán 7.0 8.0 7.7` (HK I, HK II, cả năm). Bảng lớp 12 nếu chỉ có HK I: đặt kỳ dữ liệu Học kỳ I, chọn kiểu dòng HK I và dùng `Toán 8.4`. Không nhập HK I vào điểm cả năm. Điểm chi tiết nhiều cột phải chuẩn hóa thủ công về đúng điểm trung bình học kỳ trước khi tạo gợi ý.
5. Giấy gia đình liệt sĩ/Bằng Tổ quốc ghi công: OCR gợi ý tên liệt sĩ, số bằng nếu có nhãn rõ; danh sách thân nhân và quan hệ vẫn nhập, kiểm tra thủ công. IELTS: hỗ trợ trường có nhãn rõ; phải chọn đủ Family Name và First Name(s) mới áp dụng họ tên. Chữ viết tay, dấu mộc, chữ ký, dữ liệu nhiều cột chưa xác minh tự động.

Văn bản thử (giả lập):
```
Họ và tên: Thí sinh mẫu 037
Ngày sinh: 01/01/2008
Giới tính: Nữ
Nơi sinh: Tỉnh mẫu
Dân tộc: Dữ liệu mẫu
```

## Thiết kế và giới hạn
- InputFile giới hạn 10 MB, kiểm tra phần mở rộng và chữ ký tệp cơ bản. Chỉ xử lý một trang PDF mỗi lần (1–30). ProcessStartInfo.ArgumentList, không gọi shell; timeout 60 giây, một lượt OCR đồng thời trên máy chủ; dùng thư mục tạm ngẫu nhiên, cố gắng xóa khi xong/hủy/lỗi. Nếu hệ điều hành giữ tệp hoặc tắt tiến trình đột ngột, có thể còn thư mục tạm; kiểm tra và xóa `tuyensinh-ocr-*` trong thư mục tạm của tài khoản chạy ứng dụng. Không ghi OCR vào nhật ký hoặc lưu bản scan trong database. Văn bản OCR hiển thị trong phiên, có thể xóa; dữ liệu đã áp dụng vào hồ sơ có thể xuất qua JSON như trước.
- OCR chạy trên máy chạy Blazor (không phải xử lý hoàn toàn trong trình duyệt). Chức năng xem tệp cục bộ V1.3 vẫn độc lập. Không tích hợp cloud. Chỉ dùng tệp mẫu đáng tin cậy; kiểm tra header không phải sandbox hoặc kiểm tra malware.
- Parser duyệt dòng, khớp nhãn/định dạng bảo thủ, bỏ khóa có giá trị mâu thuẫn, bỏ dòng điểm mơ hồ, không tự điền ô trống hoặc suy diễn. Độ phức tạp duyệt dòng/môn học O(L*m) với L độ dài văn bản, m=10 môn cố định, cộng chi phí dò danh sách gợi ý (tối đa số trường hữu hạn). OCR là công cụ hỗ trợ nhập, không thay thế CTDL tự cài của môn học. Không đánh đồng khớp nội dung với xác minh pháp lý hoặc đủ điều kiện tuyển sinh.
- Không thay đổi logic OTP, xếp hạng, kiểm tra học bạ theo kỳ hoặc CTDL cũ. Chưa lưu tệp lâu dài, chưa tự trích xuất bảng đa cột hoàn chỉnh, chưa xác minh chứng chỉ với đơn vị cấp. Tesseract không bảo đảm nhận dạng đúng mẫu ảnh thật; chỉ thử công cụ CLI trên ảnh tổng hợp, không dùng ảnh cá nhân người dùng.
- Build, MSTest, Blazor runtime cần chạy trên máy .NET 8. Chưa kiểm chứng C# trong môi trường đóng gói.


## Khi Visual Studio báo tiến trình thoát với code -1 (V12.0.2)

Mã -1 chỉ cho biết tiến trình đã kết thúc bất thường; không cho biết exception hay nguyên nhân cụ thể. Dừng phiên cũ, cập nhật nhánh main và thử chạy bằng **Ctrl+F5** (Start Without Debugging), hoặc Terminal trong thư mục repo:

```powershell
dotnet run --project TuyenSinh.Web -c Debug --no-launch-profile --urls http://localhost:5219
```

Mở đúng URL đang được console thông báo. Nếu lỗi tái diễn, lấy log Output của Visual Studio, phần Application trong Event Viewer của Windows và 30 dòng cuối file chẩn đoán qua PowerShell:

```powershell
Get-Content "$env:LOCALAPPDATA\TuyenSinhBTL\ocr-trace.log" -Tail 30
```

Nhật ký giới hạn dung lượng, mặc định bật trong Development (có thể bật/tắt bằng `Ocr__Diagnostics=true/false`), chỉ ghi giai đoạn xử lý, PID, mã thoát và loại exception, không ghi tên tệp, thông tin hồ sơ hoặc văn bản OCR. OCR đã dùng tiến trình riêng; việc giải mã ảnh JPG/PNG để so sánh gần giống trên Windows cũng được chuyển sang tiến trình riêng, có thời hạn và không truy cập CSDL. Nếu khâu này không đọc được ảnh, kiểm tra trùng theo dữ liệu gốc vẫn hoạt động; cán bộ phải đối chiếu thủ công.
