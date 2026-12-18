# Lộ trình phát triển — ưu tiên dễ sử dụng, hướng tới thí điểm trong nhà trường

Mỗi bản có mục tiêu người dùng, phạm vi, kiểm thử và phần đề xuất bản kế tiếp. RC không đồng nghĩa bản vận hành chính thức. Dữ liệu hiện tại chỉ giả lập.

| Bản dự kiến | Trọng tâm | Tiêu chí nghiệm thu |
| --- | --- | --- |
| V4.4 RC1 | Hướng dẫn theo vai trò, lối tắt, trạng thái hồ sơ dễ hiểu | CI build/test/HTTP xanh; thử thao tác mới trên 390px, 768px, 1440px; bàn phím và focus; không mất nháp khi mở hướng dẫn; 10 chức năng cũ còn hoạt động |
| V4.5 RC1 | Trang chủ thí sinh không tài khoản, mã tra cứu riêng; cổng cán bộ/admin riêng | CI + thử truy cập ẩn danh, hai mã tra cứu, CSRF, truy cập chéo, khôi phục phiên, reset; OTP mẫu chỉ cục bộ |
| V4.5.1 RC1 | Khôi phục kết nối Blazor, thông báo tiếng Việt, ngăn reload không chủ ý | CI, ngắt WebSocket thử và khôi phục nháp trong circuit còn hiệu lực; phân biệt lỗi circuit/khởi động lại |
| V4.6 RC1 | Lưu/khôi phục nháp SQLite, kiểm soát ghi đồng thời; giữ giao diện V5 của nhóm | Khôi phục sau reload, thu hồi/expiry, cách ly hai mã, OTP, xóa nháp nguyên tử, sáng/tối |
| V4.7 RC1 | Checklist theo bước, nhảy và focus đến mục lỗi, cảnh báo bổ sung, gợi ý chứng từ | Thử mẫu đầy đủ/thiếu, lỗi định dạng, mobile, OTP không bị bỏ qua, không tự xác nhận kết quả |
| V4.8 RC1 | Phối hợp xử lý hồ sơ giữa nhiều cán bộ | Thiết kế nhận xử lý, giữ/nhả hồ sơ có hạn, chống hai người ghi kết quả đồng thời; giữ FIFO, audit và quyền |
| V5.0 | [Thiết kế nghiệp vụ/ERD/ma trận quyền](V5_0_ARCHITECTURE.md), cập nhật PR #3 và Issue #2 theo V4.8 | G0 CI baseline; G1 duyệt [quyết định](V5_0_DECISIONS.md) với giảng viên/đơn vị tuyển sinh; chốt DBMS trước sandbox |
| V5.1 RC1 | [SQL Server sandbox](V5_1_SQLSERVER_SANDBOX.md) – lát cắt quan hệ và migration fixture; repository nghiệp vụ tiếp theo | PK/FK, transaction, concurrency, dữ liệu giả lập, đối chiếu trước/sau; backup/restore và rollback thử thành công |
| V5.2 | Phòng thực hành liên môn CTDL + SQL (chỉ dữ liệu tổng hợp) | ERD trực quan, JOIN/GROUP BY, Index, Transaction; tách khỏi kho nghiệp vụ và không chạy SQL tùy ý trên kho thật |
| V5.3 | Bảo mật và quy trình nhiều cán bộ | Quyền theo hồ sơ, xác thực mạnh, kiểm thử truy cập chéo, nhật ký, quản lý chứng từ; không dùng OTP giả lập để vận hành thật |
| V5.4 | Báo cáo/đợt tuyển sinh và triển khai thử nghiệm nội bộ | Thử tải, kiểm tra sao lưu/khôi phục, hướng dẫn vận hành, môi trường test riêng, cán bộ dùng thử và phản hồi |
| V6.0 | Ứng viên thí điểm có kiểm soát | Được nhà trường phê duyệt quy trình, bảo mật, dữ liệu, hạ tầng, trách nhiệm vận hành và nghiệm thu người dùng; không tự ý chuyển production |

Thứ tự có thể thay đổi sau phản hồi; bảo mật, quyền và dữ liệu luôn là điều kiện bắt buộc, không đợi đến V5.3 nếu phát hiện lỗi. SQL Server + EF Core được chọn cho sandbox V5.1; chưa chốt edition/hạ tầng pilot. Không thay thế SQLite trước khi có quyết định và phương án migration được duyệt.

## Mẫu báo cáo mỗi phiên bản
- Phiên bản / commit / PR:
- Vấn đề người dùng gặp:
- Đã thay đổi (chức năng và file):
- Chức năng/logic/API/DB giữ nguyên hoặc thay đổi được duyệt:
- Kiểm tra đã chạy + bằng chứng (phân biệt CI, browser và UAT):
- Hạn chế, lỗi còn lại:
- Đề xuất phiên bản tiếp theo, lý do, mức ưu tiên:
- Quyết định cần trưởng nhóm hoặc nhà trường duyệt:

## V4.4 RC1 — kiểm tra tương tác còn cần chạy
- Chưa đăng nhập: mở hướng dẫn, đọc theo vai trò, đăng nhập; đường dẫn không chứa dữ liệu cá nhân.
- Cán bộ: bấm ba lối tắt, kiểm tra đúng trang; 10 mục điều hướng không mất; thao tác thẩm định vẫn FIFO.
- Thí sinh: trạng thái chưa nộp, đang chờ, cần bổ sung, đã kiểm tra, lưu trữ; dùng bàn phím; mở hướng dẫn tab mới trong khi nhập, quay về nháp; dùng thử tiến độ và bổ sung.
- Mobile: 390px và 768px; cuộn ngang riêng thanh chức năng và bảng; không tràn trang.
- CI: kiểm tra Build, MSTest, HTTP/SSR và quyền; kiểm tra bổ sung HTTP hướng dẫn, lối tắt và CSS. CI không chứng minh kiểm tra tương tác/browser đã xong.
