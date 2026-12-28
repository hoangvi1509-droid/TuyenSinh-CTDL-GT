# V5.3 · Thực hành đối chiếu hai hồ sơ

Dùng bản mô phỏng với dữ liệu giả lập. Mở TuyenSinh.sln trong Visual Studio, chọn TuyenSinh.Web làm dự án khởi động và chạy F5. V5.3 đã có phần nhập liệu V5.2. Giữ cấu hình [SQL Server](V5_1_RC5_WEB_SQL_SERVER.md) nếu đã thiết lập. Khi chưa cấu hình, ứng dụng dùng SQLite.

## Thí sinh

Làm theo [hướng dẫn tạo phiếu A và B](V5_2_CANDIDATE.md). Mỗi mẫu dùng một phiên thí sinh riêng. Hãy giữ mã tra cứu để mở lại đúng hồ sơ. Đính kèm bộ ảnh sau khi nộp. Mỗi mã định danh mẫu chỉ dùng cho một hồ sơ trong cùng kho. Nếu đã có mẫu đó, hãy mở lại bằng mã tra cứu.

## Cán bộ

1. Mở cửa sổ riêng tư, vào cổng cán bộ. Đăng nhập tài khoản mô phỏng và chọn **Thẩm định → Nhận hồ sơ đầu hàng**. Hàng chờ xử lý theo thứ tự nộp. Nếu đang là hồ sơ khác, xem và xử lý đúng hồ sơ trước. Không đặt lại kho dùng chung.
2. Kiểm tra tên và phiên bản phiếu. Mở từng ảnh trong **Ảnh và PDF đã nộp**. Trên máy tính, phần nhập nằm cạnh ảnh. Trên điện thoại, cuộn xuống dưới ảnh. PDF mở ở thẻ riêng. Nếu thí sinh vừa thêm tệp, bấm **Tải lại danh sách**.
3. Chọn một trong hai cách sau.
   - **Thực hành nhanh**. Xem ảnh rồi bấm **Điền theo bộ ảnh A** hoặc **Điền theo bộ ảnh B**. Thao tác thay dữ liệu đối chiếu đang nhập bằng bản chép sẵn của bộ ảnh gốc. Đối chiếu danh sách thân nhân, tự tích xác nhận rà soát rồi bấm **Xem nhanh kết quả**. Nếu thiếu xác nhận, sẽ có thêm một mục cần xử lý.
   - **Tự nhập**. Đánh dấu có học bạ khi đã thấy đủ, nhập thông tin từ giấy tờ hoặc mở **Đọc OCR từ tệp này**. Chọn trang PDF nếu cần, bấm **Đọc OCR**, chọn từng dòng đúng rồi **Áp dụng các dòng đã chọn**. Đối chiếu và nhập phần còn thiếu, đánh dấu các giấy đã xem rồi bấm **Xem đối chiếu**. OCR cục bộ cần Tesseract với tiếng Việt, tiếng Anh và pdftoppm cho PDF. Đổi tệp sẽ bỏ gợi ý chưa áp dụng.
4. Nếu có sai lệch, bảng mở ở chế độ chỉ hiện các mục cần xử lý. Bấm **Xem tất cả** nếu cần xem các dòng khớp. Nhập ghi chú cho thí sinh rồi **Ghi kết quả kiểm tra**. Có thể gia hạn quyền giữ trong quá trình xử lý. Thí sinh mở lại hồ sơ để xem kết quả.

| Tình huống | Kết quả cần thấy |
|---|---|
| A · Nguyễn Minh Anh | 8 tệp, không có sai lệch, Đã kiểm tra |
| B · Trần Ngọc Linh | 7 tệp, 4 mục cần xử lý, Bổ sung nếu cần |

| Hồ sơ B | Phiếu khai | Tệp đã nộp |
|---|---|---|
| Ngày sinh trên bìa học bạ | 15/03/2008 | 18/03/2008 |
| Toán lớp 12 cả năm | 8,4 | 7,5 |
| Giấy chứng nhận gia đình liệt sĩ | Khai diện ưu tiên | Thiếu |
| IELTS Overall | 7,0 | 6,0 |

Ngày sinh trên chứng chỉ IELTS và trong danh sách thân nhân của B vẫn là 15/03/2008. Khi thiếu giấy gia đình, phần mềm ghi nhận giấy bị thiếu và bỏ qua việc so tên, số bằng giữa hai giấy khi chưa có đủ cả hai. Hồ sơ đã lưu từ phiên bản trước vẫn phát lại theo danh sách kiểm tra cũ.

## Giới hạn và cách kiểm thử

Nút điền theo ảnh kiểm tra phiên cán bộ, quyền giữ hồ sơ, phiên bản, loại, tên và nội dung của từng ảnh với tài nguyên mẫu. Khi ghi, hệ thống kiểm tra lại bộ ảnh trong giao dịch. Nếu có tệp ngoài bộ gốc, hãy dùng luồng nhập thủ công. Gợi ý OCR không tự duyệt. Trạng thái Đã kiểm tra chỉ áp dụng cho bài tập mô phỏng.

MSTest kiểm tra độc lập dữ liệu khai và chứng từ, quyền giữ, thay đổi tệp và khôi phục lịch sử. Kịch bản trình duyệt chạy trong kho thử nghiệm riêng trên SQLite và SQL Server. Không chạy kịch bản đặt lại dữ liệu trên kho nhóm.
