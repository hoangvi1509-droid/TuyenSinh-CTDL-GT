# V4.8 RC1 — Phối hợp thẩm định nhiều cán bộ

## Dùng thử
1. Mở hai trình duyệt hoặc cửa sổ riêng (cookie độc lập), đăng nhập bằng hai tài khoản mẫu trong README.
2. Chọn Thẩm định. Cán bộ A nhận hồ sơ đầu FIFO; cán bộ B bấm Cập nhật phân công để thấy chủ giữ. B không thể nhận cùng hồ sơ hay ghi kết quả.
3. A gia hạn thêm 5 phút hoặc nhả hồ sơ. B cập nhật và nhận lại đúng hồ sơ đầu hàng.
4. Cán bộ đang giữ đối chiếu rồi ghi kết quả. Kết quả, lịch sử CTDL, nhật ký cán bộ và nhả giữ cùng giao dịch.
5. Nếu thay đổi dữ liệu từ phiên khác, cập nhật phân công trước khi ghi và đối chiếu lại. Nếu đóng tab/logout, quyền giữ tự hết hạn (không chuyển token sang tab mới).
6. Nhật ký phân công hiển thị 20 sự kiện mới nhất tại màn hình Thẩm định. Toàn bộ sự kiện được ghi SQLite đến khi quản trị viên reset kho mô phỏng.

## Thiết kế và phạm vi
- FIFO tự cài trong Core vẫn là nguồn thứ tự. Chỉ một hồ sơ đầu hàng được giữ cùng lúc, không bỏ qua để xử lý song song hồ sơ sau.
- Hai bảng bổ sung review_hold (một hàng) và review_activity, tự tạo nếu chưa có; không xóa dữ liệu cũ khi mở. Reset kho demo xóa cả hai.
- Giữ gắn ID, revision, phiên xác thực và token ngẫu nhiên riêng tab. Hết hạn theo giờ server. Không lưu chứng từ đối chiếu nháp hay token phía client.
- SQLite transaction và version kiểm tra ghi đồng thời; bất kỳ ghi chung nào làm thay đổi đầu hàng đang giữ bị từ chối. Ghi unrelated được phép nhưng phiên cũ phải tải lại trước khi hoàn tất.
- Chuyển giao bằng nhả/nhận, không có chỉ định trực tiếp hoặc tự điều phối; đây là mô phỏng cục bộ, không phải quy trình chính thức.
- Các thao tác đối chiếu, OCR, OTP, dữ liệu và CSS/logo/theme giữ nguyên; thêm điều khiển trong tab Thẩm định và tài khoản mẫu thứ hai.
- Nhật ký hoàn tất dùng riêng bảng phân công cùng transaction với bản chụp Core, không thay cấu trúc AVL hiện có. Không chạy bản cũ và bản mới cùng kho.

## Nghiệm thu
10 MSTest mới: FIFO, race, phiên/tab khác, nhả/nhận, gia hạn/hết hạn, ghi kết quả đúng một lần, dữ liệu stale, bảo vệ đầu hàng, reopen/reset, quyền. Browser smoke dùng hai phiên độc lập ở 390px, kiểm tra giữ/nhả/gia hạn; CI cần xanh. Kiểm tra tương tác đầy đủ và nghiệm thu nghiệp vụ nhà trường vẫn cần thực hiện riêng.

## Tiếp theo
V5.0: chốt yêu cầu, ERD, ma trận phân quyền và phân công thực tế trước khi chuyển hệ quản trị dữ liệu; không nhập hồ sơ thật.
