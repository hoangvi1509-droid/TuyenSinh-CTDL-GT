# V5.6 · Mở chứng từ từ dòng đối chiếu

Bản này bao gồm quy trình [nhập mẫu A/B](V5_2_CANDIDATE.md), [thẩm định](V5_3_REVIEW.md), [sửa phiếu](V5_4_CORRECTIONS.md) và [so sánh hai lần nộp](V5_5_RECHECK.md). Chỉ sử dụng giấy tờ và số điện thoại giả lập.

## Mở trong Visual Studio

Lưu công việc trước khi đổi nhánh. Trong terminal của thư mục đã clone, chạy lần lượt hai lệnh.

```powershell
git fetch origin
git switch feature/v56-linked-evidence
```

Mở `TuyenSinh.sln`, đặt `TuyenSinh.Web` làm startup project, bấm F5. Giữ cấu hình SQL Server hiện có. Nếu chưa chọn kho, chương trình mặc định dùng SQLite. Hồ sơ của hai kho độc lập.

## Thử với hai cửa sổ trình duyệt

1. **Thí sinh** mở phiên riêng, chọn B · Trần Ngọc Linh và lưu mã tra cứu. Kiểm tra dữ liệu, xác nhận cam đoan và OTP mẫu, nộp phiếu rồi đính kèm 7 ảnh. Nếu B đã tồn tại trong kho, hãy dùng mã tra cứu cũ.
2. **Cán bộ** đăng nhập ở cửa sổ khác. Vào Thẩm định, nhận theo thứ tự hàng chờ, xem ảnh và điền theo bộ B. Rà soát và xác nhận quan hệ thân nhân rồi chọn Xem nhanh kết quả.
3. Bấm **Xem tệp** ở từng dòng. Cửa sổ hiện phiên bản phiếu, dữ liệu đã khai, nội dung đối chiếu và chứng từ liên quan. Bấm **Đóng** hoặc phím Esc để trở về bảng. PDF mở ở thẻ riêng.
4. Ghi kết quả sau khi kiểm tra. Thí sinh bấm **Cập nhật tiến độ** và mở **Xem tệp** tại từng yêu cầu. Nếu thiếu giấy, dùng **Chọn tệp** để bổ sung. Nếu khai sai, dùng **Đến bước** để kiểm tra và chỉnh phiếu.
5. Sau khi thẩm định lần hai, mở từng lần trong **Lịch sử thẩm định của tôi**. Cán bộ có thể mở lịch sử ở phần theo dõi tiến độ. So sánh số tệp sau dấu # nếu hai ảnh trùng tên.

| Dòng trên phiếu B | Kết quả cần kiểm tra | Chứng từ mở ra |
|---|---|---|
| Ngày sinh | Phiếu 15/03/2008, bìa 18/03/2008 | Bìa học bạ, ảnh 01 |
| Toán lớp 12 | Phiếu 8,4, ảnh 7,5 | Học bạ lớp 12, ảnh 04 |
| Chứng nhận gia đình liệt sĩ | Thiếu | Thông báo chưa có tệp |
| IELTS Overall | Phiếu 7,0, ảnh 6,0 | IELTS, ảnh 08 |

## Giới hạn của liên kết

Hệ thống lọc theo hồ sơ, phiên bản và loại chứng từ. Khi mở lịch sử, chỉ lấy tệp đã lưu đến thời điểm ghi kết quả, kể cả khi có nhiều lượt bổ sung cùng một phiên bản. Tệp có thời gian không đọc được sẽ không xuất hiện trong lịch sử. Nếu có nhiều tệp phù hợp, danh sách nhóm theo loại và xếp tệp mới nhất của mỗi loại lên đầu. Cán bộ tự xác định tệp thực tế cần dùng. Kết quả chưa lưu mã của riêng tệp hoặc số trang làm căn cứ.

Ứng dụng kiểm tra phiên và quyền trên máy chủ trước khi liệt kê và đọc tệp. Nội dung đến trình duyệt bằng luồng dữ liệu. Không tạo đường dẫn tải công khai. Đóng cửa sổ sẽ giải phóng URL tạm của bản xem. Ảnh và các gợi ý không tự sửa điểm hay tự duyệt hồ sơ.

## Ghi chú kỹ thuật cho nhóm

- `ReviewFields` tách mã cố định, tên lưu và nhãn hiển thị. Ví dụ `year.12.math` dùng cho Toán lớp 12. Khi đổi giao diện chỉ sửa nhãn hiển thị. Giữ nguyên tên đã lưu để đọc được ảnh chụp dữ liệu cũ và cột field của SQL Server. Không thêm cột, không nâng phiên bản lược đồ.
- `ReviewComparison` ghép hai lần theo mã. Trường cũ chưa biết giữ nguyên tên gốc khi so sánh, không tự gán loại tệp.
- `ReviewFiles` chỉ đọc nội dung tệp được chọn. Với n tệp của một hồ sơ và k tệp phù hợp, lọc và sắp xếp trong bộ nhớ tốn O(n + k log k) thời gian khi số loại và số trường cố định. Phần này chưa tính thời gian đọc kho và truyền ảnh. Hàng đợi FIFO không đổi.

## Lộ trình đề xuất

| Bản | Ưu tiên và cách kiểm tra |
|---|---|
| V5.7 | Cán bộ chọn tệp và trang PDF làm căn cứ cho từng lỗi. Lưu kèm lần thẩm định. Khi bổ sung tệp trùng tên, lịch sử vẫn mở đúng tệp và trang đã chọn. |
| V5.8 | Tách đợt tuyển sinh, thời gian nhận phiếu, quyền cán bộ và FIFO theo đợt. Đóng đợt vẫn tra được lịch sử. |
| V5.9 | Bảng thống kê số hồ sơ chờ, tỷ lệ bổ sung, lỗi hay gặp và thời gian xử lý. Đối chiếu báo cáo Excel với SQL Server theo quyền và đợt. |
| V6.0 | Phân công nhiều cán bộ đồng thời, kiểm thử tải, kiểm soát truy cập và sao lưu phục hồi. Trước khi thử với dữ liệu thật cần xác thực phù hợp, chính sách bảo vệ dữ liệu và nghiệm thu độc lập. |
