# V5.5 · Hai lần thẩm định của cùng một hồ sơ

Phiên bản này gồm [nhập hồ sơ](V5_2_CANDIDATE.md), [đối chiếu với ảnh](V5_3_REVIEW.md) và [chỉnh phiếu hoặc bổ sung tệp](V5_4_CORRECTIONS.md). Dùng dữ liệu giả lập. Không dùng thông tin cá nhân hoặc giấy tờ thật.

## Mở trong Visual Studio

Ở thư mục repo đã có, lưu công việc của bạn trước khi chuyển nhánh. Chạy hai dòng sau trong terminal của Visual Studio.

```powershell
git fetch origin
git switch feature/v55-review-changes
```

Mở `TuyenSinh.sln`, chọn `TuyenSinh.Web` làm startup project rồi bấm F5. Giữ cấu hình SQL Server từ V5.1 nếu có. Khi chưa cấu hình, web dùng SQLite. Hai kho độc lập. Hãy mở hai phiên trình duyệt riêng để thử hai vai trò.

## Thử phản hồi cho hồ sơ B

1. **Thí sinh** chọn B · Trần Ngọc Linh, xác nhận cam đoan ở bước 4, nhập OTP mẫu và nộp ở bước 5. Đính kèm 7 ảnh.
2. **Cán bộ** nhận đúng hồ sơ theo thứ tự nộp, xem ảnh, bấm **Điền theo bộ ảnh B**, rà soát danh sách thân nhân rồi bấm **Xem nhanh kết quả**. Nếu dữ liệu giữ nguyên, có 4 mục cần xử lý.
3. Mở **Soạn yêu cầu theo từng mục**. Chọn giấy chứng nhận gia đình liệt sĩ, chọn **Bổ sung tệp**, bấm **Chèn vào ghi chú**. Có thể thêm yêu cầu khác hoặc sửa câu chữ. Đọc lại ghi chú, tối đa 500 ký tự, rồi bấm **Ghi kết quả kiểm tra**. Việc chèn yêu cầu chỉ cập nhật bản nháp của cán bộ.
4. **Thí sinh** bấm **Cập nhật tiến độ**, đọc yêu cầu. Trong ví dụ, giả sử đã đối chiếu bản gốc và xác nhận cần sửa Toán lớp 12 thành 7,5 và IELTS thành 6,0. Kiểm tra các mục còn lại, không tự suy đoán ngày sinh. Xác nhận lại, nhập OTP mới, nộp bản 2 rồi đính kèm 7 ảnh cho bản 2.
5. **Cán bộ** thẩm định lại cùng bộ ảnh. Mở **So với lần trước** ngay trong phần xem trước. Sau khi ghi kết quả, thí sinh cũng có thể xem phần này bằng cách cập nhật tiến độ.

| Mục | Lần 1 | Lần 2 trong ví dụ |
|---|---|---|
| Toán lớp 12 | Phiếu 8,4, ảnh 7,5 | Đã khớp ở 7,5 |
| IELTS | Phiếu 7,0, ảnh 6,0 | Đã khớp ở 6,0 |
| Ngày sinh trên học bạ | Phiếu 15/03, ảnh 18/03 | Còn vướng, giữ nguyên để xác minh |
| Giấy chứng nhận gia đình liệt sĩ | Thiếu | Còn thiếu |

Nếu một mục từng sai nhưng không xuất hiện ở lần sau, bảng ghi **Chưa đối chiếu lại**. Chỉ những mục có kết quả khớp rõ ràng mới được tính vào số đã khớp. Phần so sánh không thay đổi điểm, trạng thái hay hàng chờ.

## Phần CTDL&GT dùng để giải thích khi bảo vệ

Hàng đợi FIFO giữ thứ tự nộp. Khi nộp lại, hồ sơ trở về cuối hàng. Nhật ký và danh sách các lần thẩm định vẫn giữ dữ liệu cũ. Để đối chiếu hai lần, chương trình duyệt từng dòng cũ, tìm dòng cùng tên trong lần hiện tại và đánh dấu chỉ số đã ghép trong mảng bool. Dòng chưa ghép ở lần mới được xét riêng. Với m và n là số dòng của hai lần, thời gian xấu nhất O(mn + m + n), bộ nhớ phụ O(n) ngoài danh sách kết quả. Đây là phép so sánh các bảng nhỏ, không duyệt từng cặp hồ sơ toàn trường.

## Đề xuất tiếp

| Mốc | Việc cần làm | Cách nghiệm thu |
|---|---|---|
| V5.6 | Mã cố định cho từng trường và liên kết yêu cầu với tệp liên quan | Đổi nhãn hoặc sắp xếp lại bảng vẫn đối chiếu đúng. Bấm vào yêu cầu mở đúng tệp, đúng phiên bản. |
| V5.7 | Đợt tuyển sinh, ngày mở và đóng, quyền cán bộ theo đợt | Hai đợt độc lập về hàng chờ và dữ liệu. Đóng đợt không xóa lịch sử. |
| V5.8 | Thống kê theo đợt và xuất báo cáo có kiểm soát | Đối chiếu số hồ sơ, số lượt bổ sung, thời gian xử lý với SQL Server. Chỉ xuất dữ liệu trong phạm vi được cấp quyền. |

Hiện tại, hệ thống ghép theo nhãn trường trong cùng một mã hồ sơ và so sánh hai lần gần nhất. Ghi chú là văn bản, không thay thế quyết định của cán bộ. Để triển khai thật còn cần quy trình xác thực, phân quyền, bảo vệ dữ liệu và kiểm thử phục hồi.
