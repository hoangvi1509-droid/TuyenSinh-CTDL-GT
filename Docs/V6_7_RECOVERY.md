# V6.7 · Kiểm tra đồng thời và phục hồi độc lập trên SQL Server

## Chạy thử trong Visual Studio

Chỉ thao tác với SQL Server cục bộ và kho mô phỏng đã khởi tạo theo V6.6. Dùng Terminal ở thư mục chứa TuyenSinh.sln. Cấu hình biến môi trường TUYENSINH_WEB_SQLSERVER cho tiến trình Terminal trỏ đúng kho TuyenSinhWebDemo_… như khi chạy web. Không dán mật khẩu vào mã nguồn hoặc ảnh chụp. Tài khoản bảo trì cần quyền sao lưu và tạo kho khôi phục. Dịch vụ SQL Server phải ghi được vào thư mục mặc định, máy cần đủ chỗ cho tệp sao lưu và bản phục hồi. Không cấp thêm quyền cho tài khoản web chỉ để chạy diễn tập.

1. Tạo một bản sao chỉ dùng cho diễn tập.

```powershell
dotnet run --project TuyenSinh.SqlSandbox -c Release -- --backup-web
```

2. Chỉ khi lệnh thành công, lưu lại mã 32 ký tự sau BACKUP_ID. SQL Server tạo tệp TuyenSinh_&lt;mã&gt;.bak trong thư mục backup mặc định, hoặc thư mục dữ liệu nếu máy chủ không công bố đường dẫn backup. Lệnh dùng COPY_ONLY, CHECKSUM và VERIFYONLY. Mã này không thay thế tệp sao lưu.
3. Thử khôi phục. Thay MA_BAN_SAO bằng đúng mã nhận ở trên, giữ nguyên biến kết nối chỉ tên kho nguồn.

```powershell
dotnet run --project TuyenSinh.SqlSandbox -c Release -- --restore-web MA_BAN_SAO
```

4. Kiểm tra dòng RESTORED_DB. Công cụ kiểm tra tên nguồn, loại và checksum, đọc danh sách tệp bên trong bản sao, cấp tên mới cho mỗi tệp, phục hồi thành TuyenSinhWebDemo_restore_… và chạy DBCC CHECKDB. Không ghi đè, không đổi cấu hình web. Nếu có lỗi, giữ nguyên kho chính và kiểm tra dung lượng, quyền và mã bản sao. Một kho mới tạo dở có thể còn lại. Kiểm tra tên với quản trị viên trước khi dọn các bản diễn tập.
5. Trong SSMS, kiểm tra phiên bản workspace, hàng chờ, số hồ sơ, chứng từ và số biên nhận tại thời điểm sao lưu. Khi so sánh với nguồn đang tiếp tục nhận hồ sơ, cần tính đến các lượt nộp mới sau thời điểm sao lưu.

Bản khôi phục dùng để diễn tập riêng. Không mở cho người dùng song song với kho gốc. Khôi phục cũng đưa lại trạng thái quyền, lượt giữ, lời mời và mã xác thực tại thời điểm sao lưu. Kiểm tra lại trước khi sử dụng. Bảo vệ .bak như dữ liệu gốc. Tệp không chứa kho khóa ASP.NET Core Data Protection của máy chủ. Cần phương án sao lưu khóa riêng khi dùng tài khoản cá nhân. Một tệp sao lưu trên cùng máy không bảo vệ được khi hỏng ổ đĩa.

## Đo tải

- Các lượt xem tiến độ dùng một giao dịch đọc cho quyền, dữ liệu hồ sơ và biên nhận. Các lượt đọc độc lập được dùng khóa chia sẻ SQL Server. Các lượt ghi vẫn lấy khóa độc quyền. Chưa tách ghi song song theo hồ sơ. Không tái sử dụng đối tượng hồ sơ giữa hai thí sinh.
- Kịch bản SQL Server chạy 12 phiên giả lập, mỗi phiên đọc 5 lần sau khi đã nộp 12 phiếu riêng. Kiểm tra mã phiếu, vị trí trong hàng, biên nhận và thứ tự trước/sau. Thử thêm một lượt đọc khi kết nối khác đang giữ khóa chia sẻ.
- Xem dòng V6.7 trong nhật ký SQL Sandbox của GitHub Actions. p50 là trung vị. p95 là ngưỡng mà 95% lượt đọc không vượt quá. Số liệu chỉ phản ánh lớp dịch vụ trong kho thử, chưa tính mạng, trình duyệt hoặc lượng tải tuyển sinh thực.
- Kịch bản phục hồi dùng cùng mã với hai lệnh trên trên kho dùng một lần, kiểm tra lại dữ liệu, mã tra cứu và nội dung tệp sau khi phục hồi.
