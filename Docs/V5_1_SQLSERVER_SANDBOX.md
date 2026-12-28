# V5.1 RC1 — SQL Server relational sandbox

> Đây là tài liệu baseline RC1. Với code mới, quy trình chạy nâng lên [V5.1 RC2](V5_1_RC2_SQLITE_IMPORT.md), tự sinh và đọc SQLite fixture riêng.

## Quyết định và phạm vi
Trưởng nhóm chọn SQL Server + Entity Framework Core. RC1 triển khai lát cắt **độc lập** dùng .NET 8 và provider Microsoft.EntityFrameworkCore.SqlServer 8.0.22 (cùng nhánh phiên bản với ứng dụng); SQL Server 2022 Developer container cho CI, không chốt edition production. Tham khảo [provider EF](https://learn.microsoft.com/en-us/ef/core/providers/sql-server/) và [SQL Server container](https://learn.microsoft.com/en-us/sql/linux/install-upgrade/quickstart-install-docker).

Không sửa Core, Web, Blazor, giao diện nhóm hoặc schema SQLite. Project mới không đọc file SQLite hay file JSON bên ngoài. Dữ liệu nhập được sinh từ AdmissionWorkspace.Sample + phiếu mẫu đầy đủ/HKI, round lịch sử có revision thiếu snapshot. Timestamp fixture được cố định để tái lập. Không nhập CCCD, số điện thoại, mã tra cứu, token, ảnh chứng từ, OTP hoặc dữ liệu thật.

## Chạy với Visual Studio / SQL Server
1. Cài SQL Server theo môi trường của nhóm (instance local hoặc LocalDB nếu đã có) và công cụ quản lý SSMS nếu muốn xem bảng.
2. Mở PowerShell tại thư mục repo. Thiết lập biến môi trường cho **master local**, không trỏ cơ sở dữ liệu thật:
   ```powershell
   $env:TUYENSINH_SQLSERVER = 'Server=localhost\SQLEXPRESS;Database=master;Integrated Security=True;Encrypt=True;TrustServerCertificate=True'
   dotnet run --project TuyenSinh.SqlSandbox -c Release -- --demo
   ```
   Nếu dùng LocalDB: thay Server bằng (localdb)\MSSQLLocalDB. Điều chỉnh tên instance theo máy; TrustServerCertificate chỉ dành cho demo local.
3. Chương trình tự tạo DB mới tên `TuyenSinhSandbox_<GUID>` (in ra tên DB). Không cho nhập tên DB đích, không attach file, không mở server từ xa. Mỗi lần chạy tạo DB độc lập; kiểm tra quyền tạo database. Trong SSMS chọn DB mới và xem các bảng; không dùng DB chứa hồ sơ thật.
4. Với `--verify`, chương trình chạy kiểm thử ràng buộc, rollback, stale rowversion, migration Down/Up và import lại **chỉ trên DB mới của chính lần chạy**. Không xóa database; tự dọn DB sandbox qua SSMS khi không cần, kiểm tra đúng tên trước khi xóa.
5. Web vẫn chạy như trước: `dotnet run --project TuyenSinh.Web`. SQL Sandbox không phải startup project thay thế Web.

## Lát cắt quan hệ
| Bảng | Ý nghĩa | Ràng buộc SQL |
|---|---|---|
| AdmissionPeriods | Đợt mẫu và số thứ tự FIFO tiếp theo | PK, CHECK, rowversion |
| Applications | Hồ sơ hiện hành | PK ghép đợt/mã, FK đợt và current revision, CHECK trạng thái, rowversion |
| ApplicationVersions | Phiên bản hiện có, nhóm/điểm mẫu | PK ghép, FK hồ sơ, CHECK điểm và revision |
| AcademicYears, Subjects, AcademicScores | Năm học, môn và từng điểm theo 4 kỳ | PK/FK ghép, unique danh mục, nullable score, CHECK 0..10 |
| ReviewQueue | Thứ tự hàng chờ nhập từ Core | PK đợt/sequence, FK đúng revision, filtered unique active, index FIFO |
| LegacyReviews, LegacyChecks, LegacyAudit | Lịch sử nguồn, item đối chiếu, audit | PK/FK đúng hồ sơ; đánh dấu thiếu snapshot revision cũ, không bịa bản khai |
| ImportBatches | Hash nguồn và số lượng đối chiếu | PK/FK đợt, hash và counts |

Migration `20261218000100_InitialRelational` dùng SQL DDL Up/Down trong EF Core; model mapping viết tay. Chưa có model snapshot do migration thủ công; trước migration tiếp theo cần tạo snapshot/migration scaffold và xác minh tương thích schema. Không coi DDL hiện tại là ERD đầy đủ.

## Kiểm thử và đối chiếu
- Source fixture có 38 hồ sơ (36 mẫu Core + 2 mẫu học bạ), 240 ô điểm gồm NULL, 3 lớp x 10 môn x 4 loại kỳ x 2 phiếu. Lịch sử trước khi sửa revision giữ nguyên.
- Import transaction: shell → revision → FK current revision → queue/audit/history → manifest. Reconcile từng trường thuộc lát cắt, thứ tự queue, điểm NULL, số round, item, audit, hash. Import lại cùng digest không nhân bản.
- `--verify`: composite FK, filtered unique active, CHECK điểm, FK current revision, rollback, rowversion; sau các ghi thất bại đối chiếu lại nguồn. Migration Down rồi Up, import fixture lại.
- CI chạy container SQL Server dùng mật khẩu ngẫu nhiên, bind loopback, xóa container khi kết thúc. Cổng nghiệm thu cũ vẫn chạy riêng. Chỉ coi SQL integration đạt khi job SQL Server xanh, không dựa vào Build.
- Chưa có kiểm thử concurrent claim/OTP hoàn chỉnh; các ràng buộc trên kiểm tra ghi stale và bảo toàn FIFO nhập, không cung cấp workflow claims SQL.

## Chưa triển khai
Không port toàn bộ 25 mục phiếu, định danh/grant/session/draft/OTP, chứng từ/BLOB/OCR, review lease/activity, cấp quyền theo đợt, nhiều đợt thật hoặc migration từ kho SQLite thật. Do đó không cho phép dùng CSDL này thay thế SQLite hay migrate dữ liệu người dùng. SQL Server RC1 chưa phải cutover, backup/restore production hay kết luận an toàn. Bước tiếp theo RC2: mở rộng mapping và migration từ **bản SQLite fixture riêng**, reconcile toàn bộ dữ liệu, sau đó xây repository nghiệp vụ có concurrency/lease và test trước khi nối UI.
