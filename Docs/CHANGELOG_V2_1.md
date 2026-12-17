# V2.1
- Thêm `WorkspaceSnapshot` và phục dựng danh sách, bảng băm, FIFO, AVL và lịch sử thẩm định.
- SQLite cục bộ: giao dịch lưu bản chụp, kiểm tra phiên bản, kho chứng từ BLOB, OCR theo trang.
- Tự lưu sau nộp/sửa phiếu, thẩm định, bổ sung, lưu trữ; hiển thị lỗi và thử lưu lại, xác nhận trước khi reset.
- Kho chứng từ tích hợp trong tiến độ và FIFO; tải bản gốc, đọc và lưu OCR; giữ phiên bản tệp cũ.
- Chỉ loopback; không thêm API tải tệp công khai hoặc phân quyền thật.
- Giữ 9 danh mục và nghiệp vụ xếp hạng, OTP, đối chiếu cũ. Thêm 7 MSTest.
- Chưa nghiệm thu .NET runtime. Không có dữ liệu cá nhân thật trong ZIP.
