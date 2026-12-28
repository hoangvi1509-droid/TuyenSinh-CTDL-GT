# V5.1 RC5 — Web với SQL Server (demo tương thích)

## Kiến trúc
Web vẫn dùng Core CTDL (snapshot + FIFO + review), cùng CandidateWorkspace, StaffReviewWorkflow, Razor/CSS hiện hữu. Store giữ tên SqliteWorkspaceStore để giữ API; chọn SQLite hoặc SQL Server. SQL Server Web có 7 bảng nghiệp vụ tương thích và một marker schema, độc lập với 25 bảng nghiên cứu RC4. Đây là bước cầu nối, không phải thay thế hoàn toàn mô hình quan hệ RC4. Không đồng bộ/migrate tự động giữa hai kho.
- Một SQL transaction ngắn khóa ứng dụng bằng sp_getapplock, gồm workspace/version, mã tra cứu băm, nháp, lease băm token/session, audit, tài liệu BLOB và OCR. SQL Server 2019+ cho collation UTF8 quota, CI 2022.
- Mặc định vẫn SQLite. SQL opt-in; không fallback khi lỗi. Chỉ localhost/local instance, database tên TuyenSinhWebDemo_... đã tạo trước, schema marker hoặc DB trống. Không tự drop/create database trong Web.
- Đăng nhập cán bộ/admin và cấp mã tra cứu thí sinh không tài khoản như trước. OTP mô phỏng; dùng nguyên LocalOcrService (nếu máy cài công cụ OCR, UI cũ vẫn gọi; mới kiểm chứng đọc/ghi kết quả OCR mẫu, chưa chạy OCR ảnh thật).
- CI: tạo DB ngẫu nhiên trên container; kiểm thử service thật và HTTP/SSR; không chạm kho SQLite thường. Không đưa dữ liệu thật vào demo.

## Cài đặt với Visual Studio/SSMS
1. Cài .NET 8 SDK, Visual Studio có ASP.NET và web development, SQL Server 2022 Developer/Express, SSMS. Mở solution và chọn TuyenSinh.Web làm Startup Project.
2. Trên instance SQL local bằng SSMS, chạy trên master: `CREATE DATABASE [TuyenSinhWebDemo_Nhom];` Đây là database demo độc lập; không chọn database đang sử dụng. Tài khoản cần quyền tạo bảng trong DB demo, default schema dbo, không cần đưa mật khẩu vào repo.
3. PowerShell (cửa sổ local, trong thư mục chứa solution):
```powershell
$env:TUYENSINH_STORE_PROVIDER = "SqlServer"
$env:TUYENSINH_WEB_SQLSERVER = "Server=localhost;Database=TuyenSinhWebDemo_Nhom;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
dotnet run --project TuyenSinh.Web
```
Với Express, Server=localhost\SQLEXPRESS. Với Visual Studio, cấu hình biến môi trường tương tự trong profile local không commit chuỗi có mật khẩu, hoặc mở VS từ PowerShell đã đặt biến. TrustServerCertificate chỉ dành cho loopback demo.
4. Mở địa chỉ localhost do console báo; xác nhận log Storage provider: SqlServer. SSMS: refresh Tables, tra cứu số dòng workspace/candidate_access (không hiển thị hash, nội dung nhạy cảm).
5. Quay lại SQLite: đóng app, bỏ hai biến, chạy lại. Hai kho không đồng bộ. Không dùng database sandbox RC4 hay tên master. Không tự nhập hồ sơ thật.

## Còn thiếu trước Final
Mô hình quan hệ RC4 chưa là source of truth của Web; cần chuyển đổi chuẩn hóa đầy đủ, parity và kiểm thử cutover/rollback; kiểm thử Blazor tương tác SQL, OCR engine thật, phân quyền triển khai/HTTPS, retention/backup, audit và bảo mật độc lập. Không tuyên bố sẵn sàng sản xuất.
