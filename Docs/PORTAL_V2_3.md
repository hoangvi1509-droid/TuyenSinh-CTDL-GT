# V2.3 – Cổng thí sinh và bàn điều hành

## Mục tiêu
Giảm thao tác nhập phiếu dài; làm rõ hồ sơ đang ở bước nào và giấy tờ còn thiếu. Không thay đổi tiêu chí kiểm tra hoặc xếp hạng. Không dùng cho tuyển sinh thật.

## Hướng dẫn demo
1. Dừng V2.2. Giải nén V2.3, mở `TuyenSinh.sln`, chọn `TuyenSinh.Web`, F5. Dùng .NET 8 SDK.
2. Đăng nhập `thisinh01` / `ThiSinh01!Demo`. Nếu chưa nộp, nhấn Nhập phiếu, Điền mẫu. Nếu đã có dữ liệu V2.2, tiến độ cũ được giữ; dùng hồ sơ khác hoặc tài khoản admin để đặt lại **chỉ khi muốn xóa kho demo**.
3. Qua năm bước: thông tin cá nhân, sơ tuyển/định danh, học tập, dự tuyển/cam đoan, rà soát/OTP. Nút quay lại giữ dữ liệu nháp; sau khi rời bước OTP, mã cũ không sử dụng lại. Không cho nộp khi chưa OTP hợp lệ. Hủy hoặc tải lại làm mất nháp. Nếu nộp bị xung đột phiên bản, cần hủy nháp và nạp lại, không ghi đè dữ liệu.
4. Nộp phiếu và mở kho chứng từ. Checklist căn cứ loại đã lưu cho phiên bản hiện tại; tệp thuộc phiên bản cũ hiển thị riêng, có thể cần nộp lại. Nhiều tệp cùng loại chỉ tính một loại. Mục Chứng từ khác không chứng minh đủ giấy tờ khi có nhiều yêu cầu; cán bộ kiểm tra thủ công. Lớp 12 mới có HK I có thể tải phiếu HK I nhưng không thay điểm cả năm.
5. Đăng nhập `canbo` / `CanBo!Demo22` ở profile trình duyệt khác. Tổng quan có bảng công việc và lối tắt; nhấn Thẩm định hồ sơ đầu hàng. Dùng OCR/đối chiếu theo hướng dẫn trước. Nếu cần bổ sung, ghi kết quả. Thí sinh nạp lại tiến độ để xem lỗi mới nhất. Không có thông báo SMS/email thật hoặc cập nhật tự động giữa các tab.
6. Thí sinh bổ sung chứng từ hoặc chỉnh phiếu theo yêu cầu rồi nộp lại FIFO. Cán bộ nạp lại SQLite trước khi xử lý thay đổi từ tab khác.
7. Admin (`admin` / `QuanTri!Demo22`) xem trung tâm quản trị, xuất JSON, thống kê, nhật ký và thao tác đặt lại cũ. JSON không sao lưu tệp/OCR; không đặt lại kho đang cần giữ.

## Phạm vi kỹ thuật
- `Candidate.razor`: wizard, trạng thái, thông báo dựa trên dữ liệu đã nạp.
- `ExamFormFields.razor`: VisibleStep mặc định 0 nên cổng cán bộ hiển thị toàn bộ như trước.
- `DocumentArchive.razor`, `PortalChecklist.cs`: gợi ý chứng từ, không tự xác minh. Kiểm tra quyền/phiên bản của store vẫn được dùng. Với d tệp và k loại gợi ý, duyệt O(kd), bộ nhớ O(k), k tối đa nhỏ và cố định.
- `Home.razor`: chỉ xem trước 5 phần tử FIFO; không thêm cơ chế chọn hồ sơ ngoài thứ tự. `AuthPages.cs`: chỉ đổi nhãn phiên bản.
- Không sửa Core, OTP service, CandidateWorkspace, DemoAccounts, Program, SQLite store, OCR, database schema hoặc API. Dùng chung kho `v22` để bảo toàn dữ liệu; không mở đồng thời hai phiên bản.

## Nghiệm thu cần chạy trên .NET 8
- `NGHIEM_THU.cmd` (Build Release/MSTest), `Tools/check_http_v22.py` theo tài liệu AUTH_V2_2.
- Kiểm tra wizard: quay lại giữ nháp, lỗi bắt buộc ngăn vào OTP, OTP sai/hết hạn, nộp thành công, phiên hết hạn, xung đột phiên bản.
- Kiểm tra checklist: hồ sơ thường, ưu tiên gia đình liệt sĩ và IELTS, lớp 12 HK I, nhiều tệp cùng loại, phiên bản cũ, hồ sơ khác không được tính. Năm MSTest mới tập trung vào helper checklist.
- Kiểm tra trạng thái sau thẩm định, yêu cầu bổ sung, nộp lại; FIFO và quyền cũ không đổi.
- Kiểm tra admin/cán bộ/thí sinh theo tài liệu V2.2; mobile ở local responsive viewport (máy chủ vẫn chỉ cho loopback).

Kết quả hiện tại: `Results/V2_3_static.txt` và `Results/V2_3_browser.txt` là kiểm tra tĩnh, SQL tham chiếu và HTML mẫu dùng CSS thực tế. Chưa chạy .NET/Blazor/MSTest/HTTP. Không tuyên bố bảo mật sản xuất hoặc tính pháp lý của chứng từ.
