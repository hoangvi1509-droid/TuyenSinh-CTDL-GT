# V2.1 — Lưu hồ sơ và chứng từ SQLite

**Mô phỏng học tập, chạy cục bộ. Không đưa thông tin, giấy tờ thật lên hệ thống.** Không mã hóa DB, không đăng nhập/phân quyền thật. Không triển khai ra mạng hoặc qua reverse proxy. Bản hiện tại vẫn dùng OTP mô phỏng. Không xác minh nguồn gốc chứng từ hay quyết định tuyển sinh thật.

## Cách chạy
Visual Studio 2022, workload ASP.NET and web development, .NET 8 SDK, NuGet restore Microsoft.Data.Sqlite 8.0.22. Mở `TuyenSinh.sln`, chọn `TuyenSinh.Web`, F5. Hoặc `dotnet run --project TuyenSinh.Web`. Địa chỉ http://localhost:5217. Tesseract/Poppler như tài liệu OCR V1.4–1.5. Không cần cài server SQL. Ứng dụng chỉ nhận kết nối loopback trực tiếp.

## Dữ liệu lưu ở đâu?
`Environment.SpecialFolder.LocalApplicationData/TuyenSinhBTL/v21/admissions.sqlite3` (Windows thường là `%LOCALAPPDATA%\TuyenSinhBTL\v21\admissions.sqlite3`). DB ở ngoài wwwroot, không có endpoint công khai để lấy chứng từ. Lần đầu tạo 36 hồ sơ giả lập. Không tự khởi tạo lại nếu kho đã được đặt trống. Tệp DB chỉ được tạo khi chạy ứng dụng, không có DB chứa dữ liệu thật trong ZIP.

- `workspace`: một bản chụp JSON có phiên bản schema, danh sách hồ sơ, FIFO theo thứ tự, kết quả kiểm tra hiện hành, lịch sử từng lần và nhật ký AVL. Bản chụp không chứa OTP/mật khẩu. Tất cả cập nhật nghiệp vụ được lưu trong giao dịch và kiểm tra bản chụp trước commit.
- `documents`: từng tệp BLOB gắn mã hồ sơ, phiên bản phiếu, loại giấy tờ, tên, MIME và thời điểm tải. Chỉ được tải vào phiếu hiện hành đang chờ hoặc cần bổ sung. Các tệp của phiên bản cũ vẫn giữ được. Kho tối đa 200 tệp, 100 MB nội dung, mỗi tệp tối đa 10 MB. Kiểm tra chữ ký đầu tệp chỉ là kiểm tra định dạng sơ bộ.
- `ocr_results`: khóa ghép ID chứng từ + số trang; lưu văn bản, TSV và thời gian. Đọc lại cùng trang cập nhật OCR nháp cũ; không xóa lịch sử thẩm định đã ghi. Tổng nội dung OCR tối đa 50 MB. Không tự áp dụng vào phiếu hoặc xác nhận tính thật giả.

## Thử luồng lưu và mở lại
1. Tổng quan -> Bắt đầu phiên trống -> xác nhận (xóa toàn bộ kho demo gồm chứng từ, OCR; nếu cần sao lưu hãy dừng ứng dụng trước và sao chép DB cùng các tệp phụ nếu có). Xuất JSON trước chỉ giữ dữ liệu nghiệp vụ, không giữ BLOB/OCR. Lưu trữ hồ sơ không xóa tệp.
2. Nhập phiếu mẫu, xác thực mật khẩu `Demo@12345` và OTP demo, nộp. Kiểm tra thanh trạng thái SQLite phải ghi đã lưu. Nếu ghi thất bại, thay đổi chỉ trong bộ nhớ, nhấn thử lưu lại; không đóng trang khi chưa lưu.
3. Vào Bổ sung & tiến độ, chọn hồ sơ; hoặc Kiểm tra FIFO (phiếu chi tiết đầu hàng). Chọn loại chứng từ và tải `Data/OcrDemo/Bang_CaNam_gia_lap.png`. Nhấn Lưu chứng từ vào SQLite. Tải bản gốc để kiểm tra; không dùng ảnh thật.
4. Nhấn OCR đã lưu -> Đọc OCR và lưu kết quả. Nếu PDF chọn trang 1–30. Có thể tải bản gốc vào bàn OCR V1.5 để lấy gợi ý cột hoặc sao chép văn bản. Kho OCR này **không tự chuyển TSV vào bàn đối chiếu**. Kết quả vẫn phải xác nhận thủ công.
5. Thẩm định hồ sơ với dữ liệu độc lập, ghi kết quả; bổ sung chứng từ hoặc chỉnh phiếu nếu cần. Kiểm tra FIFO và lịch sử. Việc gắn tệp không tự đổi trạng thái hay tự duyệt.
6. Dừng F5, mở lại. Kiểm tra đúng mã, phiên bản, thứ tự FIFO, nhật ký, kết quả đã ghi, file và OCR. Phiếu đang nhập, OTP, gợi ý chưa lưu không được khôi phục.
7. Mở hai tab cùng kho, thực hiện một thay đổi nghiệp vụ ở tab 1. Tab 2 lưu với phiên bản cũ phải bị từ chối, không ghi đè. Xuất JSON giữ thay đổi trong phiên nếu cần rồi nạp lại. Tệp đính kèm ghi giao dịch độc lập; thay đổi phiên bản nghiệp vụ khiến thao tác tệp cũ bị từ chối. Đây không phải quản lý nhiều người dùng.

## Liên hệ với CTDL&GT
SQLite chỉ làm lớp lưu trữ; khi mở lại, `AdmissionWorkspace.Restore` dựng lại ApplicantList và IdIndex, nạp FIFO đúng thứ tự, chèn nhật ký vào AVL, giữ lịch sử thẩm định. Không dùng SQL để thay thế Merge Sort, Binary Search, Trie, Max-Heap, Graph/BFS hoặc xếp hạng. Việc lưu bản chụp toàn phần có chi phí theo tổng kích thước dữ liệu, không phải O(1); thích hợp cho demo nhỏ. Không tuyên bố hiệu năng hệ quản trị thực tế.

## Kiểm thử
`NGHIEM_THU.cmd`: build Release, chạy MSTest. Thêm 7 phương thức kiểm thử phục dựng FIFO, dữ liệu phiếu, xung đột, BLOB/OCR, sai định dạng, phiên bản cũ và reset. `python Tools/check_v21.py` chạy các kiểm tra cũ và DDL/SQL tham chiếu bằng Python. Môi trường đóng gói không có .NET SDK: chưa chạy NuGet restore, build, MSTest, Blazor hoặc SQLite provider .NET. Không suy ra kiểm thử C# đạt từ Python.
