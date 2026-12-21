# V6.5 · Sửa từng mục theo yêu cầu thẩm định

Bản mô phỏng dùng hồ sơ giả lập. Phiếu cũ, căn cứ và kết quả thẩm định trước được giữ nguyên. Chỉ thí sinh quyết định giá trị khai lại. Cán bộ kiểm tra phiên bản mới.

## Mở bằng Visual Studio

Nếu đã clone kho nhóm, lưu những thay đổi cá nhân trước khi chuyển nhánh. Trong thư mục của kho chạy hai lệnh sau.

```sh
git fetch origin
git switch feature/v65-guided-corrections
```

Mở TuyenSinh.sln, chọn TuyenSinh.Web làm Startup Project rồi nhấn F5. Giữ cấu hình SQL Server đã dùng, sao lưu kho thử trước khi nâng cấp. Không đặt lại dữ liệu của nhóm để thử tính năng. Đọc [hướng dẫn khôi phục](V6_3_RECOVERY.md) và [đọc ảnh học bạ](V6_4_GRADE_PHOTO.md) khi cần.

## Thử với mẫu B

1. Thí sinh chọn B · Trần Ngọc Linh. Nộp bằng OTP mẫu, gắn đủ 7 ảnh mẫu B. Giữ mã tra cứu bí mật.
2. Cán bộ ở một phiên khác nhận đúng hồ sơ. Kiểm tra ảnh, dùng bộ số liệu B, xác minh quan hệ thân nhân, chọn căn cứ và ghi kết quả. Chỉ dùng bộ mẫu với hồ sơ tương ứng.
3. Thí sinh chọn **Cập nhật tiến độ**. Mở **Sửa ngay · Toán lớp 12**. Ô điểm có nhắc giá trị lần trước và số liệu đối chiếu. Chọn **Xem căn cứ** để kiểm tra ảnh đã có vào lúc thẩm định.
4. Thử nhập 7,5. Bấm **Khôi phục điểm cũ** để lấy lại 8,4, sau đó nhập lại 7,5. Nút khôi phục chỉ động đến ô này. Có thể dùng **Mục tiếp theo** hoặc mở danh sách để chuyển thẳng đến IELTS.
5. Nhập IELTS Overall là 6. Xác nhận lại ở bước 4. Tại bước 5, đọc bảng so sánh trước khi gửi OTP mẫu. Chỉ những mục bị yêu cầu xem lại mới xuất hiện trong bảng.

| Mục trên phiếu mẫu B | Lần nộp trước | Cán bộ đối chiếu | Bản nháp thử |
|---|---|---|---|
| Ngày sinh | 15/03/2008 | Bìa ghi 18/03/2008, IELTS ghi 15/03/2008 | Giữ nguyên, cần xác minh |
| Toán lớp 12 | 8,4 | 7,5 | Đổi sang 7,5 |
| Chứng nhận gia đình | Có khai ưu tiên | Thiếu tệp | Giữ nguyên diện ưu tiên |
| IELTS Overall | 7 | 6 | Đổi sang 6 |

Bài thử cố ý để lại hai mục. Khi nộp lại, xác thực bằng OTP mới, đính kèm tệp cho **phiên bản mới** và chờ cán bộ thẩm định lại. Ảnh của lần trước vẫn thuộc lần trước. Khi chỉ thiếu giấy tờ và không phải sửa phiếu, dùng **Chọn tệp → Lưu chứng từ → Gửi yêu cầu thẩm định lại** trên phiếu hiện tại.

## Ý nghĩa của bảng

- **Đã đổi** và **Giữ nguyên** so sánh giá trị của ô trong nháp với phiếu của cùng mã và cùng phiên bản. Hai cách viết 7 và 7,0 cho cùng một điểm được tính là giống nhau. Với giấy chứng nhận, bảng theo dõi lựa chọn ưu tiên, không xác nhận đã đủ tệp.
- **Đối chiếu riêng** dành cho tài liệu hoặc dòng cũ không ánh xạ được đến ô nhập. Không tự kết luận đã xử lý. Quyết định thẩm định và nội dung chứng từ vẫn thuộc luồng cán bộ.
- Chỉ cho khôi phục điểm cả năm hoặc IELTS khi ô còn phù hợp, có thay đổi và đúng với giá trị vừa hiển thị. Thao tác được thực hiện trên nháp rồi yêu cầu xác nhận lại. Thí sinh vẫn cần kiểm tra các thông tin khác trên phiếu.

## Kiểm tra trong kho mã

CorrectionProgressTests kiểm tra khóa hồ sơ và phiên bản, cách so sánh, cách khôi phục một ô và các dòng chưa thể quy về dữ liệu nhập. Tools/check_reconnect_browser.py thử luồng trên màn hình 390 px, bao gồm xem lại tệp gốc, giữ nháp, sửa hai mục, đọc bảng và thẩm định phiên bản mới.
