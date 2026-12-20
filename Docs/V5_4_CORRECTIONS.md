# V5.4 · Thí sinh xử lý yêu cầu bổ sung

Mở nhánh `feature/v54-guided-corrections` để thử toàn bộ V5.2–V5.4 trên một bản. Mở giải pháp `TuyenSinh.sln`, chọn `TuyenSinh.Web` làm startup project và bấm F5. Dùng kho dữ liệu giả lập của nhóm và cấu hình sẵn có. Không xóa kho khi thử.

## Thử với Trần Ngọc Linh

1. Tạo [hồ sơ B và đính kèm 7 ảnh](V5_2_CANDIDATE.md). Lưu mã tra cứu. Trong cửa sổ riêng tư khác, đăng nhập cán bộ và [hoàn tất thẩm định](V5_3_REVIEW.md).
2. Quay lại cửa sổ thí sinh. Bấm **Cập nhật tiến độ**. Thẻ **Mục cần xem lại** hiện bốn vấn đề cùng số liệu của lần nộp trước.
3. Đối chiếu trước với giấy tờ gốc. Phần mềm không tự thay giá trị thí sinh đã khai bằng số đọc trên ảnh.

| Mục cần kiểm tra | Cách thao tác |
|---|---|
| Ngày sinh | Chọn bước 1. Bìa học bạ ghi 18/03/2008 nhưng IELTS và danh sách thân nhân ghi 15/03/2008. Cần xác minh nguồn đúng trước khi sửa. |
| Toán lớp 12 | Chọn bước 3. Ô Toán lớp 12 đang là 8,4. Nếu bảng điểm gốc đúng, nhập 7,5. |
| IELTS Overall | Chọn bước 4. Nếu chứng chỉ gốc đúng, sửa 7,0 thành 6,0. |
| Thiếu chứng nhận gia đình | Nếu đúng diện đã khai, bấm **Chọn tệp** ở dòng này để chọn đúng loại và tự tải giấy mô phỏng còn thiếu. Nếu sai diện, kiểm tra lại bước 1. |

## Chọn đúng cách nộp lại

- **Sửa nội dung trên phiếu**. Trong khi nhập, mở **Đối chiếu với lần thẩm định trước** để chuyển giữa các mục mà vẫn giữ nội dung nháp. Xác nhận lại bước 4, lấy OTP mới ở bước 5 và nộp. Sau đó đính kèm tệp cho phiên bản mới. Tệp của bản trước vẫn nằm trong lịch sử.
- **Chỉ bổ sung giấy tờ**. Chọn tệp, bấm **Lưu chứng từ**. Kiểm tra tệp đã xuất hiện trong kho, ghi nội dung bổ sung và gửi yêu cầu thẩm định lại. Nếu còn tệp chưa lưu, nút chuyển sang sửa phiếu sẽ nhắc lưu hoặc bỏ tệp.
- **Chưa rõ nội dung cần sửa**. Đọc ghi chú và liên hệ cán bộ. Thí sinh không thể tự đánh dấu thay cho việc rà soát của cán bộ.

Bộ B chủ đích thiếu giấy và có thông tin mâu thuẫn. Không dùng ảnh của A cho B. Việc chuyển bước, sửa nháp hoặc đính kèm tệp không đồng nghĩa cán bộ đã kiểm tra lại.

## Đề xuất ở thời điểm V5.4

Xem [phần đã làm và đề xuất mới nhất](V5_5_RECHECK.md) trong bản V5.5.

| Phiên bản | Ưu tiên | Điều kiện để nghiệm thu |
|---|---|---|
| V5.5 | Cán bộ ghi rõ từng yêu cầu sửa phiếu, bổ sung tệp hoặc xác minh thêm | Sau khi thí sinh nộp lại, cán bộ mở được thay đổi cũ và mới của từng mục và tệp liên quan. Giữ lịch sử cũ. |
| V5.6 | Quản lý đợt tuyển sinh và phân công theo đợt | Đóng đợt thì ngừng nhận phiếu mới. Thông tin, quyền và hàng chờ của từng đợt độc lập. |
| V5.7 | Thống kê thời gian xử lý, lỗi hay gặp, xuất báo cáo | Đối chiếu số liệu trên màn hình với dữ liệu SQL Server, lọc theo đợt và kiểm tra quyền xuất. |

Mọi phiên bản trên vẫn là mô phỏng. Trước khi xem xét dữ liệu thật, cần quy trình bảo vệ thông tin cá nhân, xác thực thực tế, quản lý quyền, nhật ký truy cập và kiểm thử phục hồi dữ liệu.
