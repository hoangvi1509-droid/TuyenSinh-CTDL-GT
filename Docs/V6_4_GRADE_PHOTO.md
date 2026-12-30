# V6.4 · Đọc điểm từ ảnh học bạ

1. Dùng mẫu A, vào **Bước 3 → Điền điểm cả năm từ ảnh học bạ**. Chọn **Lớp 12** và ảnh [Bang_CaNam_gia_lap.png](../Data/OcrDemo/Bang_CaNam_gia_lap.png) trong thư mục Data/OcrDemo.
2. Nhấn **Đọc điểm từ ảnh**. Chọn **Xem ô** bên cạnh Toán. Đối chiếu vùng có khung xanh trên ảnh gốc. Phiếu mẫu A đang có 8,4. Bảng thử là một ảnh độc lập với điểm Toán 7,8.
3. Chọn riêng Toán, bấm **Điền 1 ô đã chọn**. Kiểm tra điểm lớp 12 được thay đổi, hai lớp còn lại giữ nguyên. Chọn **Hoàn tác lần điền lớp 12** để trả về 8,4 trước khi tiếp tục dùng bộ mẫu A.
4. Khi cần đọc lớp khác, chọn lại lớp và ảnh tương ứng. Kiểm tra các ô trống, tự nhập nếu ảnh không rõ. Xác nhận lại ở bước 4 và dùng OTP mới ở bước 5.

### Điều kiện sử dụng

- Chỉ nhập dữ liệu mẫu. Máy chủ cần Tesseract kèm ngôn ngữ vie và eng. Nếu chương trình không nằm trong PATH, đặt biến môi trường Ocr__Tesseract trỏ đến tệp thực thi, rồi khởi động lại web. Nhập tay vẫn hoạt động khi không có OCR.
- Ảnh JPG, PNG hoặc WebP tối đa 10 MB cho một lớp mỗi lượt. Dùng ảnh ngay ngắn, đủ tên môn và ba tiêu đề HK I, HK II, Cả năm. Kiểu học bạ khác, ảnh nghiêng hoặc chữ viết tay có thể không đọc được. Ảnh mẫu A/B dùng cho đối chiếu không nhất thiết có đủ ba cột này.
- Chỉ lấy điểm cột Cả năm, không suy ra từ điểm thành phần hoặc điểm đánh giá lại. Không đọc vào lớp thiếu kết quả cả năm. Bỏ qua các ô thiếu, mâu thuẫn hoặc có độ tin cậy nhận dạng thấp. Nhận dạng vẫn có thể sai. Nên đối chiếu từng môn.
- Không có ô nào được chọn sẵn. Nếu điểm thay đổi trong lúc đọc hoặc trước khi hoàn tác, toàn bộ thao tác bị từ chối để giữ các sửa đổi tay. Hoàn tác chỉ áp dụng cho lần điền gần nhất khi chưa đổi ảnh, lớp hay rời bước.
- OCR thực hiện trên máy chạy web. Ảnh nguồn được xử lý tạm, không tự động trở thành chứng từ đã nộp. Sau khi gửi phiếu, đính kèm tài liệu theo hướng dẫn trong kho chứng từ.
