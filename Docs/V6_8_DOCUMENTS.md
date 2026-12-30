# V6.8 · Kiểm tra ảnh và PDF trước khi lưu

Dành cho kho mô phỏng. Không chọn hồ sơ cá nhân thật. Cổng thí sinh vẫn mở bằng mã tra cứu, không yêu cầu tài khoản cán bộ.

## Cách thử

1. Mở phiếu của thí sinh, vào **Kho chứng từ**. Chọn loại giấy tờ dự định nộp, sau đó chọn ảnh JPG, PNG, WebP hoặc PDF tối đa 10 MB. Tệp được đọc tạm trên máy chạy ứng dụng. Tệp chưa được gắn vào hồ sơ.
2. Đợi bảng **Kiểm tra trước khi lưu**. Nếu ảnh nhỏ, mờ, lóa hay tối, thử chụp lại. Đặt trang trên mặt phẳng, tránh bóng đổ, lấy nét vào dòng điểm và giữ đủ bốn góc. Ở bước 3 của phiếu, ảnh chọn để điền điểm cũng được đo chất lượng.
3. Nếu nội dung có dấu hiệu của loại giấy tờ khác, đọc lý do và so với bản gốc. Bấm **Đổi sang…** khi đồng ý hoặc tự chọn loại bằng ô phía trên. Ứng dụng không tự đổi loại, chép điểm hay xác nhận tính xác thực.
4. Nếu có cảnh báo số trang, đối chiếu các tệp đã nộp trong phiên bản hiện tại. Có thể chụp lại, ghép đủ trang vào PDF hoặc đính kèm thêm tệp. Bấm **Bỏ tệp đã chọn** nếu cần thay tệp. Bấm **Lưu chứng từ** khi đã kiểm tra.
5. Nếu không có bộ nhận dạng, chọn **Dừng kiểm tra** khi đang chờ hoặc kiểm tra thủ công sau khi thông báo xuất hiện. Các kiểm tra dung lượng, định dạng, phiên đăng nhập và quyền lưu của máy chủ vẫn áp dụng.

## Giới hạn

- Trình duyệt tính độ sáng, độ tương phản và phương sai Laplacian trên ảnh thu nhỏ tối đa 1280 px. Cảnh báo là ước lượng. Ảnh nhiều nền trắng hoặc ít chữ có thể bị cảnh báo nhầm. Ảnh chất lượng tốt không bảo đảm nội dung đúng.
- Máy chạy web cần Tesseract với vie và eng. Đọc PDF cần thêm Poppler với pdfinfo và pdftoppm. Có thể đặt đường dẫn bằng Ocr__Tesseract, Ocr__PdfInfo và Ocr__PdfToPpm rồi khởi động lại ứng dụng. Tệp do người dùng chọn được xử lý tạm trong thư mục riêng cho mỗi lượt và được dọn sau khi đọc. Không lưu kết quả đọc thử vào kho OCR của cán bộ.
- Với PDF, đọc tối đa bốn trang đầu. Thiếu công cụ đếm trang thì chỉ thử trang đầu. Không suy ra trang ngoài phạm vi đã đọc là thiếu. Dấu hiệu số trang dựa trên chữ in dạng “Trang 1/3”, “Trang 1 trên 3” hoặc “Page 1 of 3”. Tệp không đánh số cần kiểm tra thủ công. Không ghép tự động các ảnh tải riêng.
- Gợi ý loại dựa trên chữ đọc được trong tài liệu. Nếu không đủ dấu hiệu hoặc xuất hiện nhiều loại, hệ thống không đề xuất đổi. Cán bộ vẫn phải đối chiếu bản gốc.

## Mở bản tích hợp

Trong kho đã clone, lưu công việc đang sửa và chạy lệnh dưới đây từ Terminal của Visual Studio.

```sh
git fetch origin
git switch feature/v68-document-preflight
```

Mở TuyenSinh.sln, chọn TuyenSinh.Web làm Startup Project, khôi phục các gói NuGet rồi F5. Giữ nguyên cấu hình SQL Server của nhóm. Sao lưu trước khi nâng cấp, ưu tiên chạy bằng một kho thử riêng. Tham khảo [tài khoản cán bộ](V6_6_OFFICERS.md) và [sao lưu SQL Server](V6_7_RECOVERY.md).
