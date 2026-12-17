# V1.5 — Đọc bảng điểm theo tọa độ và bàn đối chiếu

## Cách dùng
1. Chạy Visual Studio/.NET 8 như V1.4. Cài Tesseract 5 có `vie`, `eng` (và Poppler nếu đọc PDF dạng ảnh); xem `OCR_V1_4.md`.
2. Phiếu đăng ký dự thi → điền phiếu giả lập → xác thực mật khẩu và OTP demo → nộp. Vào Kiểm tra FIFO, chọn học bạ mẫu. Chọn kỳ dữ liệu thực tế của từng lớp (HK I hoặc cả năm).
3. Trong khung OCR, chỉ chọn tệp một lần. Nhấn Xem chứng từ đã chọn: ảnh xuất hiện bên cạnh dữ liệu, PDF mở trong thẻ trình duyệt. Đối với PDF, chọn số trang đúng. Khi nhấn Đọc OCR, chỉ trang chọn được xử lý; không nạp toàn bộ PDF vào kết quả. Không gửi dữ liệu ra ngoài máy chạy Blazor.
4. Chọn kiểu trích xuất đúng:
   - **Học bạ cả năm (tự tìm 3 cột từ ảnh):** tìm tiêu đề HK I, HK II, cả năm theo tọa độ. Bỏ qua cột đánh giá lại. Không dịch điểm khi ô trống.
   - **Phiếu HK I có ĐĐGtx/ĐĐGgk/ĐĐGck/ĐTBmhk:** yêu cầu nhận dạng đủ bốn tiêu đề, trật tự ngang rõ. Chỉ lấy ĐTBmhk; không lấy điểm giữa kỳ/cuối kỳ, không tính lại điểm trung bình.
   - Nếu tiêu đề OCR không rõ, chuyển sang kiểu dòng chuẩn hóa và sửa văn bản thủ công. Ví dụ `Toán 7.2 8.1 7.8` hoặc `Vật lí | 6.0 | | 7.0 | 9.0 | nhận xét`. HK I: `Toán 8.6`. Chỉ dùng văn bản do cán bộ xác nhận. Sửa raw text sẽ bỏ TSV cũ; muốn dùng tọa độ phải đọc OCR lại. Đổi trang PDF xóa gợi ý cũ.
5. Gợi ý được tạo ngay sau khi đọc, chưa có dòng nào được chọn. So sánh sơ bộ giá trị OCR và phiếu khai. HK I/HK II không đối chiếu trực tiếp với điểm cả năm. Với dữ liệu không có trường tương ứng, hiển thị Không so sánh trực tiếp. Chọn riêng các dòng đã xem giấy gốc, nhấn Áp dụng. Kiểm tra tất cả trường còn trống hoặc sai lệch; nhập tay nếu cần.
6. Nhấn Xem đối chiếu ở cuối quy trình, xem các dòng tô màu; nhấn Ghi kết quả kiểm tra khi đã kiểm tra dữ liệu. Kết quả xem trước là ảnh chụp trạng thái tại thời điểm bấm, không tự cập nhật sau chỉnh sửa. Chỉ hồ sơ đủ điểm cả năm và đạt kiểm tra mới vào xếp hạng mẫu theo logic V1.4.

## Dữ liệu demo (không có thông tin thí sinh thật)
- `Data/OcrDemo/Bang_HKI_gia_lap.png`: ĐTB HK I Toán 8.6, Vật lí 8.5, Tin học 8.3; Hóa học trống.
- `Data/OcrDemo/Bang_CaNam_gia_lap.png`: Toán 7.2/8.1/7.8, đánh giá lại 9.0; Vật lí 6.0/trống/7.0; Tin học 8.2/8.8/8.6. Cột đánh giá lại không dùng làm điểm cả năm.
- Hai `.tsv` là kết quả nhận dạng bằng Tesseract CLI trên ảnh giả lập, dùng làm fixture kiểm thử; không lấy từ ảnh cá nhân đã gửi.

## Thuật toán
Tesseract xuất đồng thời txt và TSV (tọa độ, kích thước, độ tin cậy và chữ từng từ). `GradeTableOcr` lọc từ, tìm tiêu đề cột, sắp xếp chèn theo tọa độ Y để gom hàng, theo X để đọc tên môn; đối chiếu tên môn chuẩn hóa và tọa độ cột. Chỉ đọc ô có đúng một token số trong khoảng 0–10 và độ tin cậy OCR tối thiểu 60 (không phải xác suất chính xác). Các tiêu đề có ngưỡng riêng, chỉ nhận một số biến thể chữ đã biết; nếu thiếu hoặc trùng tiêu đề thì không gợi ý. Dòng trùng có điểm mâu thuẫn bị loại ở trường tương ứng. Giới hạn 2 MB TSV và 2.500 từ cho bộ phân tích. Chi phí xấu nhất O(n²) vì sắp xếp chèn và dò tiêu đề, O(n) bộ nhớ; n là số từ trên trang. Không dùng Dictionary, HashSet, LINQ hay Array.Sort trong phần mới. Tesseract chỉ cung cấp nhận dạng ký tự; CTDL&GT thuộc khâu tổ chức và đối chiếu.

## Giới hạn
- Chỉ hỗ trợ cấu trúc hai loại bảng điểm mẫu; trang bị xoay, chữ tay, gấp góc, con dấu chồng, cột lệch hoặc OCR đọc nhầm tiêu đề có thể không cho gợi ý hoặc cho giá trị sai. Không suy luận ô thiếu, không tự duyệt hồ sơ. Chưa đánh giá trên tập ảnh học bạ thực tế.
- Không thay đổi quy tắc xét tuyển mô phỏng. Chưa có xác thực SMS thật, database, phân quyền hay xác minh pháp lý. PDF xem ở thẻ mới, không hiển thị toàn bộ bên cạnh như ảnh. Không lưu ảnh/PDF lâu dài. Tệp tạm được dọn sau OCR theo cơ chế V1.4; chỉ dùng dữ liệu đã ẩn danh.
- Phiên bản đóng gói chưa chạy .NET 8 vì thiếu SDK. Chạy `NGHIEM_THU.cmd` để build/test. Kiểm tra Tesseract CLI, dữ liệu tọa độ bằng Python và mẫu HTML Chromium không thay thế MSTest/runtime.
