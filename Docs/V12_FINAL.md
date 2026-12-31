# Tuyển sinh V12.0 FINAL · Hướng dẫn bảo vệ CTDL&GT

Bản học tập sử dụng hồ sơ giả lập. Chỉ chạy trên máy demo. Các ngưỡng, ngành, thứ tự xét và giấy báo đều phục vụ minh họa. Không nhập dữ liệu cá nhân thật.

## Mở chương trình

- **Gói Windows** — Cài ASP.NET Core Runtime 8, giải nén toàn bộ thư mục, mở `Chay-demo.cmd` và giữ cửa sổ lệnh. Truy cập [Cổng cán bộ](http://127.0.0.1:5219/login) và mở [Cổng thí sinh](http://127.0.0.1:5219/) trong cửa sổ riêng tư. Dừng bằng Ctrl+C. Nếu cổng 5219 đang được dùng, dừng phiên demo cũ trước. Dữ liệu gói demo nằm tại `%LOCALAPPDATA%\TuyenSinhBTL\V12-Demo\acceptance.sqlite3` và được giữ sau khi tắt.
- **Visual Studio** — Mở `TuyenSinh.sln`, chọn `TuyenSinh.Web` làm dự án khởi động, nhấn Ctrl+F5. Dùng địa chỉ hiển thị trong Output. Cấu hình SQL Server hiện tại vẫn dùng được. Sao lưu kho trước khi nâng cấp. Mở ứng dụng sẽ tự bổ sung bảng còn thiếu.
- **Tài khoản thử cục bộ** — Quản trị viên dùng `admin` với `QuanTri!Demo22`. Cán bộ dùng `canbo` với `CanBo!Demo22`. Đây là tài khoản mô phỏng cục bộ. OCR ảnh cần Tesseract, OCR từ PDF cần thêm Poppler. Giấy báo sử dụng phông Arial trên Windows hoặc DejaVu Sans trên Linux. Gói không chứa bộ OCR, SQL Server hoặc .NET Runtime.

## Chuẩn bị trước buổi trình bày

Tạo đợt thử còn hạn tại **Tổng quan**. Chọn đúng đợt ở hai cửa sổ đăng nhập. Quản trị viên cấp mã qua danh sách mẫu. Thí sinh chọn **Đăng ký tài khoản**, dùng mã kích hoạt và OTP mô phỏng. Nộp bộ A, gắn đủ ảnh rồi để cán bộ đối chiếu và ghi kết quả khớp. Cần trạng thái **Đã kiểm tra** và đủ ba điểm tổ hợp cả năm của từng lớp 10, 11, 12. Để minh họa dự bị, chuẩn bị thêm hồ sơ đủ điều kiện với mã và giấy tờ mẫu riêng. Chỉ chọn AT cho cả hai khi thử tranh một suất.

## Kịch bản trình bày 7 phút

| Phút | Người trình bày thao tác | Kết quả cần chỉ ra |
|---|---|---|
| 0–1 | Quản trị mở **Xét tuyển**, điền cấu hình mẫu, lưu | Mỗi ngành có chỉ tiêu và sàn độc lập |
| 1–2 | Thí sinh tải lại nguyện vọng, chọn AT rồi KT, lưu | Không cho trùng ngành, phiếu gốc giữ nguyên |
| 2–3 | Cán bộ chạy mô phỏng và lưu lần xét. Quản trị đặt AT về 0, lưu, chạy lại và lưu lần hai | So sánh hai lần, hồ sơ đủ điểm chuyển sang KT nếu còn chỗ |
| 3–4 | Quản trị chốt chỉ tiêu, chọn **Khóa chỉnh sửa nguyện vọng**, lưu, chạy lại và lưu lần cuối | Chọn đúng bản đã khóa. Duyệt xong thí sinh vẫn chưa thấy kết quả |
| 4–5 | Quản trị công bố và xác nhận. Thí sinh **Cập nhật kết quả xét tuyển** | Chỉ có kết quả cá nhân. Tải giấy báo PDF và xác nhận nhận suất hoặc từ chối |
| 5–6 | Quản trị tải lại lịch sử, xem trạng thái, xét bổ sung và xuất Excel | Thí sinh dự bị nhận suất nếu có chỗ phù hợp. Nếu không có ai phù hợp, số lời mời bằng 0 |
| 6–7 | Mở danh sách đã xét và danh sách dự bị | Giải thích xử lý đồng điểm và điều kiện được mời bổ sung |

Nếu cần chứng minh cơ chế dự bị mà chỉ có một tài khoản, dùng kiểm thử AllocationLesson.Build() và dữ liệu tổng hợp trong Core. Bản V12.0.3 không còn trình chiếu bài học thuật toán trong giao diện nghiệp vụ. Để thử nhiều phương án, lưu và so sánh trước khi công bố. Mỗi đợt chỉ công bố một lần. Chọn đợt mới để thử lại. **Bắt đầu phiên trống** xóa hồ sơ, lịch sử xét, lời mời, phản hồi và nguyện vọng. Cấu hình ngành được giữ lại. JSON phiên làm việc không bao gồm các bảng xét tuyển. Chỉ bản sao toàn bộ cơ sở dữ liệu mới lưu các bảng này.

## Câu hỏi dễ gặp

**Tại sao không dùng FIFO để chọn người trúng tuyển ngay từ đầu?** FIFO giữ thứ tự đến của hồ sơ khi thẩm định. Khi xét điểm, Max-Heap lấy điểm lớn nhất trước. Đồng điểm thì so điểm môn đầu giảm dần rồi mã hồ sơ tăng theo thứ tự ký tự. Mỗi người đi lần lượt qua tối đa ba nguyện vọng và dừng ngay khi được xếp.

**Điều gì xảy ra khi người đứng đầu từ chối?** Người đã nhận và người đang chờ trả lời vẫn giữ chỗ. Chỉ người chưa được xếp, đủ sàn và có nguyện vọng phù hợp mới vào danh sách dự bị. Quản trị viên chủ động chạy bổ sung. Hệ thống giữ thứ hạng ban đầu, xét theo FIFO đã sắp hạng. Mỗi lời mời chỉ được trả lời một lần. Chưa có thời hạn tự động thu hồi.

**Nếu hai tab cùng bấm xác nhận?** Cả hai giao dịch phải đọc lại cùng kết quả trên máy chủ. Giao dịch sau chỉ được ghi khi lời mời vẫn đang chờ và đúng vòng. Nếu mất kết nối lúc bấm, tải lại kết quả trước khi thử lại. Cổng không tự phát lại thao tác ghi.

**Độ phức tạp thế nào?** Đẩy và lấy đỉnh Max-Heap tốn O(log n), tổng thời gian xếp hạng O(n log n). Bảng băm tra mã trung bình O(1). Hàng đợi vòng lấy đầu O(1), thêm cuối trung bình O(1). Phần minh họa giữ các ảnh chụp từng bước cho đúng năm hồ sơ, độc lập với dữ liệu đợt.

## Kiểm thử và giới hạn

- V11.1 lưu bản xét theo đợt. Bản gốc được giữ nguyên khi bổ sung. V11.2 cho quản trị duyệt và công bố. V11.3 ghi phản hồi. V11.4 xuất Excel và PDF. V11.5 minh họa cấu trúc dữ liệu. V11.6 kiểm tra quyền, giao dịch, hồ sơ thay đổi và giới hạn chỗ. V11.7 cải thiện kết nối, phân trang và tránh đọc toàn bộ kho hai lần khi lưu nguyện vọng.
- V12.0 đóng gói và kiểm thử. Từ mã nguồn, chạy `dotnet test TuyenSinh.sln -c Release`. Trên máy có Python 3.10+ và .NET 8 SDK, chạy `python Tools/package_demo.py` để tạo thư mục chạy thử trong Results. Công cụ từ chối ghi đè thư mục đã có.
- Sau công bố, bảng kết quả phản ánh thời điểm chốt. Thay đổi hồ sơ không tự sửa bản đã công bố. Nếu hồ sơ nhận suất đã đổi phiên bản, trạng thái hoặc điểm, hệ thống dừng xác nhận hoặc bổ sung để cán bộ kiểm tra. Không có chức năng thu hồi quyết định đã công bố. Giấy báo và Excel chỉ là tài liệu mô phỏng.
