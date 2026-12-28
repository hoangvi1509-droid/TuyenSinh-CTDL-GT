# V9.1 Integration — hợp nhất V9.0 và nhánh giao diện của John Thanh

**Phạm vi:** Bản mô phỏng học tập. Nhánh riêng `feature/v91-integration`. Hai đầu vào
V9.0 `eed4da81` và `main` của John Thanh (`Thanhuoa`) `bf85a36b`.
Không thay đổi cấu trúc CSDL, không nhập dữ liệu hoặc tài khoản từ nhánh main.

## Rà soát commit

Điểm là đánh giá kỹ thuật định tính trước kiểm thử, dựa trên mức hữu ích, khả năng
tích hợp và rủi ro; không phải tỷ lệ chính xác khi nhận dạng ảnh hoặc điểm kiểm thử UX.

| Commit | Nội dung bổ sung | Hiệu quả / 10 | Quyết định tích hợp |
|---|---|---:|---|
| [62337388](https://github.com/hoangvi1509-droid/TuyenSinh-CTDL-GT/commit/62337388) | Màu thương hiệu, sáng/tối, nút thao tác | 8 | Nền giao diện chung, tiếp nối thiết kế mới nhất. |
| [e33815ec](https://github.com/hoangvi1509-droid/TuyenSinh-CTDL-GT/commit/e33815ec) | Đăng ký tài khoản thí sinh, admin tạo cán bộ, băm mật khẩu, khóa tài khoản | 7 | Ý tưởng quản trị tốt; giữ tài khoản cán bộ cá nhân, mời/kích hoạt, TOTP và quyền theo đợt của V9. Không đưa tài khoản thí sinh hay bảng SQLite riêng vào V9 vì trái yêu cầu truy cập phiếu không cần tài khoản và không tương thích SQL Server. |
| [4d65e3a0](https://github.com/hoangvi1509-droid/TuyenSinh-CTDL-GT/commit/4d65e3a0) | Điều chỉnh bố cục đăng nhập, kích thước form | 8 | Dùng CSS và khung xác thực mới; giữ toàn bộ biểu mẫu/luồng xác thực V9. |
| [fe61fbc7](https://github.com/hoangvi1509-droid/TuyenSinh-CTDL-GT/commit/fe61fbc7) | Claude vision đọc học bạ, parser JSON, gợi ý trường/xếp loại/điểm, Tesseract dự phòng và kiểm thử | 6 | Tiềm năng giảm gõ tay, cần đo đối chiếu ảnh. Bản gốc tự điền kể cả sai lớp/kỳ, lấy độ chắc chắn từ chữ số trùng nhau. Tích hợp dịch vụ, chặn sai lớp/kỳ/điểm sai, dùng độ chắc chắn đúng ô, xem trước và chọn từng giá trị; mặc định tắt đám mây. |
| [07e4933e](https://github.com/hoangvi1509-droid/TuyenSinh-CTDL-GT/commit/07e4933e) | Chuẩn hóa bảng/form/lab, cấu trúc tab, cuộn ngang | 8 | Dùng các component bảng và phòng lab tương thích, giữ lớp xử lý nghiệp vụ V9. |
| [1615c92e](https://github.com/hoangvi1509-droid/TuyenSinh-CTDL-GT/commit/1615c92e) | CSS tập trung, sidebar, menu di động, điều hướng URL, icon và trang xác thực | 9 | Dùng site.css, sidebar, drawer, icon của tác giả; giữ route /staff và nút điều hướng V9 để không mất công việc đang xử lý. Giữ CSS nghiệp vụ chuyên biệt; không nhập URL điều hướng của main. |
| [bf85a36b](https://github.com/hoangvi1509-droid/TuyenSinh-CTDL-GT/commit/bf85a36b) | Dashboard, minh họa FIFO, tỷ lệ hồ sơ, typography số, tinh chỉnh sáng/tối | 9 | Dùng dashboard, thẻ chỉ số và minh họa hàng đợi lấy dữ liệu V9. Giờ chào theo giờ Việt Nam. |

## Các nguyên tắc giải quyết xung đột

- V9.0 là chuẩn nghiệp vụ: SQL Server/SQLite, thẩm định hai cấp, phân công, kho chứng từ, biên nhận bí mật, OTP, phân quyền, phục hồi, khóa và sao lưu giữ nguyên.
- Main cung cấp giao diện mới. Dùng `site.css`, `Ui.cs`, khung sidebar và dashboard của thành viên, điều chỉnh để vẫn dùng các callback V9. Chưa loại bỏ CSS cũ vì các widget nghiệp vụ V9 cần chúng.
- Không chuyển đổi CSDL hay nhập tài khoản của main. Không sao chép công cụ cấu hình AI của thành viên/ảnh chụp cũ vào ứng dụng.
- Giữ màn hình học bạ V9 với OCR trên máy, ba cột HK I, HK II, Cả năm, xem vị trí điểm, chọn và hoàn tác. AI là lựa chọn nâng cao riêng, mặc định tắt.
- Không để gợi ý AI tự xác minh hồ sơ hoặc tự quyết định điểm. Mọi gợi ý chỉ vào phiếu nháp sau khi người dùng đối chiếu, chọn ô; kiểm tra giá trị trước khi áp dụng để không ghi đè thay đổi mới. Sai lớp, thiếu thông tin lớp hoặc không phải bảng cả năm thì không áp dụng. Độ chắc chắn AI chỉ là tự ước lượng.
- Khi muốn thử nghiệm riêng bằng dữ liệu giả lập, cấu hình server `Ai__EnableCloudPractice=true`, `Ai__Model` là model hợp lệ của tài khoản Anthropic và `ANTHROPIC_API_KEY` (không commit key). Người dùng phải đồng ý trước mỗi ảnh. Địa chỉ API cố định, không chuyển hướng, giới hạn 5 MB, 30 giây và 2 yêu cầu đồng thời. Không dùng ảnh thật; xem điều kiện lưu dữ liệu/chi phí của dịch vụ trước khi bật. Không có API key hoặc model mặc định trong code. Kiểm thử tích hợp dùng HTTP giả, không gửi bất kỳ ảnh gì ra dịch vụ thật.

## Chạy thử cùng nhóm

Dừng ứng dụng trong Visual Studio. Đảm bảo các thay đổi cục bộ được commit hoặc stash
trước khi chuyển nhánh. Dùng `git fetch origin` và `git switch --track origin/feature/v91-integration`
nếu chưa có nhánh cục bộ, hoặc `git switch feature/v91-integration` và `git pull --ff-only` nếu đã có.
Mở `TuyenSinh.sln`, chọn project khởi động `TuyenSinh.Web`, chạy theo README. Giữ cấu hình SQL Server đang dùng;
không chạy reset trên CSDL có dữ liệu cần giữ. Kiểm tra thí sinh ở / và cán bộ ở /login, /staff.

## Kiểm thử

GitHub Actions chạy toàn bộ bộ kiểm thử V9, thêm kiểm thử parser JSON, chất lượng ô OCR,
chặn gửi ảnh khi chưa bật, kiểm tra HTTP giả, và áp dụng chọn ô chống ghi đè.
Kiểm thử browser mở sidebar ở desktop/mobile, đổi sáng tối, AI mặc định tắt; chạy
các luồng thẩm định cũ trên SQLite và SQL Server. Kết quả thật nằm ở CI của PR;
không coi điểm đánh giá định tính là kết quả thực nghiệm.
