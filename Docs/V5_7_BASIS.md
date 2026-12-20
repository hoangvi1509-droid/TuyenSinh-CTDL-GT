# V5.7 · Lưu tệp và trang làm căn cứ

1. Tạo [mẫu A hoặc B](V5_2_CANDIDATE.md), nộp phiếu và ảnh, rồi đăng nhập cán bộ ở cửa sổ riêng.
2. Nhận hồ sơ theo [quy trình thẩm định](V5_3_REVIEW.md). Bấm **Xem đối chiếu**, sau đó chọn **Xem tệp** ở dòng cần kiểm tra.
3. Chọn tệp. Nếu là PDF, nhập số trang từ 1 đến 30. Bấm **Chọn làm căn cứ**. Máy chủ dùng công cụ pdftoppm của Poppler để kiểm tra trang tồn tại. Nếu máy chưa có công cụ, cài Poppler hoặc cấu hình Ocr__PdfToPpm đến tệp thực thi. Ảnh chỉ dùng trang 1.
4. Đóng cửa sổ, kiểm tra các dòng đã chọn rồi bấm **Ghi kết quả kiểm tra**. Chọn căn cứ là tùy chọn. Bản tạm chưa ghi sẽ bị bỏ khi thay đổi kết quả, đổi hồ sơ hoặc tải lại. Mỗi dòng lưu tối đa một căn cứ.
5. Trong lịch sử, **Xem tệp** ưu tiên căn cứ đã ghi. Mở liên kết PDF để xem trang được chọn nếu trình duyệt hỗ trợ nhảy trang. Các tệp liên quan khác vẫn xem được. Thí sinh chỉ xem căn cứ của mình.

Bảng review_basis lưu mã lượt thẩm định, hồ sơ, phiên bản, mã trường, mã tệp và trang. Ghi trong cùng giao dịch với kết quả và kiểm tra lại loại tệp, phiên bản và quyền giữ hồ sơ. Bản ghi trước V5.7 không bị gán căn cứ tự động. Bản sao lưu đầy đủ cơ sở dữ liệu giữ được tệp và liên kết. JSON của Core không chứa các tệp và bảng liên kết. Chỉ dùng dữ liệu mô phỏng.
