# V4.0 — Hướng dẫn giao diện tuyển sinh

Bản mô phỏng học tập độc lập, không phải cổng tuyển sinh chính thức. Chỉ dùng hồ sơ giả lập. V4.0 là bản cải tiến giao diện trên V3.1, không thay đổi quyết định nghiệp vụ hoặc quy chế xét tuyển.

## Giao diện
- Nhận diện TS do nhóm tự thiết kế, không dùng biểu trưng cơ quan chính thức. Màu navy cho điều hướng, xanh ngọc cho thao tác chính, vàng cho mục cần bổ sung; sai lệch OCR vẫn có chữ và màu cảnh báo.
- 10 chức năng ở trên cùng, có số thứ tự và trạng thái đang chọn. Desktop từ 1151px hiển thị một hàng; 801–1150px dùng hai hàng; từ 800px trở xuống cuộn ngang. Dùng Tab để tới các nút, liên kết “Chuyển đến nội dung chính” xuất hiện khi focus.
- Dashboard đưa tiêu đề lên trước, trạng thái SQLite thành thanh gọn; năm ô chỉ số có nhãn riêng. Giữ tất cả thao tác lưu, nạp lại, xác nhận, xuất và phân quyền cũ.
- Cổng thí sinh dùng phiếu năm bước hiện có, bảng tiến độ và checklist; các trường định danh chỉ đọc được phân biệt bằng nền nhạt. Bảng điểm rộng cuộn trong bảng, không xóa cột.
- Bàn OCR hai cột trên vùng đủ rộng, một cột khi hẹp. Vẫn yêu cầu cán bộ xác nhận gợi ý. PDF vẫn mở trình xem trình duyệt; không có thay đổi công cụ OCR.
- Phòng học và thực nghiệm dùng cùng phong cách; không sửa thuật toán hoặc số liệu đo. Không bổ sung số liệu hiệu năng giả.
- Đăng nhập, đăng xuất, từ chối truy cập có chung khung trình bày mới. Không sửa POST, CSRF, cookie hoặc quyền truy cập. Giữ theme sáng, không thêm chế độ tối ở đợt này.

## Chạy và kiểm tra
1. Dừng bản cũ nếu đang chạy. Giải nén, mở TuyenSinh.sln trong VS2022 với .NET 8 SDK và workload ASP.NET. Chọn TuyenSinh.Web, F5.
2. Đăng nhập canbo / CanBo!Demo22. Quan sát tổng quan, mở từng nút trên thanh điều hướng. Nạp lại SQLite nếu tài khoản khác vừa cập nhật.
3. Đăng nhập thisinh01 / ThiSinh01!Demo ở profile khác. Thử phiếu 5 bước, OTP mẫu, upload chứng từ giả lập và xem tiến độ. Không sử dụng dữ liệu thật.
4. Cán bộ kiểm tra FIFO, OCR, sai lệch và yêu cầu bổ sung; thử thay đổi kích thước cửa sổ từ desktop sang mobile. Không cần reset kho để thử giao diện.
5. Admin / QuanTri!Demo22 (tên tài khoản `admin`) có thể xuất JSON; không reset kho nếu chưa sao lưu.
6. Chạy NGHIEM_THU.cmd để build Release và chạy MSTest. Sau đó chạy Tools/check_http_v22.py theo tài liệu AUTH_V2_2.md khi web đang chạy nếu muốn kiểm tra HTTP. Các thao tác trực tiếp trên Blazor vẫn cần thử thủ công.

## Bằng chứng đóng gói
- `Results/V4_0_static.txt`: chuỗi kiểm tra tĩnh và mô hình tham chiếu V3.1 trở về trước.
- `Results/V4_0_browser.txt`: 5 màn hình × 5 chiều rộng (360, 480, 768, 1024, 1440 px), HTML dựng lại theo bố cục Razor, với CSS thực tế. Kiểm tra không tràn toàn trang, số nút và focus menu/skip link. Không kiểm tra hành vi C#.
- `Tools/check_ui_v40.py`: tái lập mẫu layout bằng Python + Playwright + Chromium. Có thể đặt biến môi trường `PREVIEW_DIR` để xuất PNG.
- `Results/V4_0_manifest.txt`: so sánh nội dung với ZIP V3.1, xác nhận Core, Tests, Program.cs, dịch vụ lưu trữ/xác thực/OCR và JS không đổi; AuthPages chỉ sửa HTML trả về.

## Giới hạn
Chưa có .NET SDK trong môi trường đóng gói, chưa build hoặc chạy MSTest, HTTP và Blazor thực tế. 116 là số phương thức test hiện diện, không phải số test đã pass. OTP vẫn mô phỏng, SQLite chưa mã hóa và chỉ chạy cục bộ; không triển khai dùng hồ sơ thật. V4.1 ưu tiên rà soát logic toàn hệ thống, rồi nghiệm thu runtime trước khi chốt Final.
