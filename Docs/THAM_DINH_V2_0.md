# V2.0 — Quy trình thẩm định, yêu cầu bổ sung và theo dõi tiến độ

## 1. Phạm vi
Giữ phiếu 25 mục, học bạ theo kỳ, OTP mô phỏng, OCR cục bộ và đối chiếu V1.5. Thêm mục **Bổ sung & tiến độ** (9 màn hình tổng cộng). Không phải hệ thống tuyển sinh chính thức; không nhập thông tin thật. Không thêm dịch vụ ngoài, database, SMS thật hoặc phân quyền. Dữ liệu và lịch sử chỉ sống trong phiên Blazor. Xuất JSON là bản chụp, chưa hỗ trợ nhập lại.

## 2. Hai luồng bổ sung khác nhau
- Sai nội dung phiếu: sửa phiếu, xác thực OTP mẫu mới, nộp lại. Số phiên bản phiếu tăng 1; kết quả hiện hành bị vô hiệu, lịch sử cũ giữ nguyên.
- Thiếu hoặc sai chứng từ nhưng không sửa phiếu: chọn hồ sơ Cần bổ sung, ghi rõ nội dung bổ sung (1–500 ký tự), đưa lại cuối FIFO. Số phiên bản phiếu không tăng; kết quả hiện hành bị vô hiệu. Đây chỉ là ghi nhận nghiệp vụ; chưa tải/lưu chứng từ dài hạn. Cán bộ phải nhập/đọc lại toàn bộ chứng từ khi đến lượt.
- Chỉ hồ sơ có phiếu chi tiết và trạng thái Cần bổ sung dùng được luồng thứ hai. Hồ sơ mẫu V1.0 sửa cờ giấy tờ bằng luồng chỉnh sửa cũ. Không thể đưa hồ sơ đã lưu trữ, đã kiểm tra hoặc đang chờ vào FIFO bằng nút bổ sung.

## 3. Demo từng bước
1. Tổng quan → Bắt đầu phiên trống → Xác nhận. Nhập phiếu mẫu HS037 và xác thực mật khẩu Demo@12345 + OTP trong hộp SMS mẫu. Nộp phiếu.
2. Kiểm tra FIFO → nạp dữ liệu giấy tờ mẫu. Sửa một điểm học bạ hoặc bỏ chọn Có học bạ. Xem đối chiếu, nhập ghi chú và Ghi kết quả kiểm tra.
3. Bổ sung & tiến độ → lọc Cần bổ sung → Xem chi tiết. Mở lần thẩm định đầu, thấy các dòng cần xử lý và ghi chú. Xếp hạng không có hồ sơ này.
4. Nộp thêm một phiếu khác để kiểm tra thứ tự. Quay lại HS037, chọn luồng bổ sung chứng từ, ghi chú, xác nhận. HS037 phải ở cuối hàng chờ, không xuất hiện hai lần.
5. Kiểm tra FIFO: xử lý phiếu đứng trước; tới HS037, cung cấp lại dữ liệu chứng từ khớp. Ghi kết quả. Nếu đầy đủ và khớp, trạng thái Đã kiểm tra. Nếu có điểm cả năm cần thiết, hồ sơ mới đủ điều kiện xếp hạng mẫu.
6. Mở Tiến độ / đối chiếu từ danh sách hồ sơ: hai lần thẩm định vẫn có đủ, kèm mã phiếu, phiên bản, thời gian, dữ liệu đối chiếu và kết quả. Nhật ký AVL ghi các thao tác. Xuất JSON để kiểm tra trường ReviewRounds.
7. Thử phiếu mẫu mới có HK I lớp 12. Chỉ bổ sung chứng từ không thể thay đổi kỳ khai báo của phiếu; muốn có điểm cả năm phải sửa phiếu và xác thực lại. Không suy diễn điểm cả năm từ HK I.

## 4. CTDL&GT
- Circular Queue: quản lý thứ tự FIFO; thao tác enqueue/dequeue O(1) khấu hao, Remove quét O(q), đưa hồ sơ lại cuối không làm đảo thứ tự các hồ sơ khác.
- Hash Table: tra mã hồ sơ trung bình O(1), xấu nhất O(n). Danh sách liên kết vẫn lưu hồ sơ.
- List<ReviewRound>: lưu từng lần kiểm tra theo thứ tự thời gian; mỗi lượt sao chép mảng CheckItem để không bị thay đổi sau chỉnh sửa. Lọc theo mã O(r + k), r là tổng lượt, k là số dòng kết quả sao chép. Bộ nhớ lịch sử O(r + K) với K là tổng dòng đối chiếu (chưa tính chuỗi).
- AVL Tree: nhật ký có khóa số thứ tự duy nhất, chèn O(log a). Lọc nhật ký một hồ sơ hiện duyệt danh sách kết quả AVL O(a); chưa xây chỉ mục phụ theo mã. 
- Graph/BFS: giữ bốn trạng thái Pending, NeedsCorrection, Verified, Archived. Bổ sung và sửa phiếu đều chuyển NeedsCorrection → Pending; không có bước nhảy thẳng sang Verified. BFS minh họa đường đi trạng thái, không tự duyệt hồ sơ.
- Kiểm tra nội bộ: giữ bất biến FIFO, xác minh kết quả lịch sử, khóa thứ tự tăng và phiên bản không vượt hiện tại. Xếp hạng chỉ xét Verified có đủ điểm mẫu.

## 5. Nghiệm thu
`TuyenSinh.Tests/ReviewWorkflowTests.cs` gồm 9 phương thức MSTest mới; chạy cùng bộ cũ bằng `NGHIEM_THU.cmd`. Không có .NET SDK ở môi trường đóng gói, nên chưa xác nhận Build/MSTest/Blazor. Script Python chỉ kiểm tra tĩnh và fixture tham chiếu, không thay thế kiểm thử C#.

## 6. Giới hạn
- Ghi chú và các kết quả đối chiếu là dữ liệu mô phỏng, không phải chứng nhận hợp lệ pháp lý. Không tự động duyệt tuyển sinh.
- Không lưu toàn bộ các phiên bản phiếu gốc hoặc bản scan: lưu số phiên bản, tên nhóm trường thay đổi trong audit và snapshot các dòng đối chiếu từng lượt. Chưa có cơ chế phục hồi lịch sử sau khi đóng phiên.
- Không xác thực danh tính thật; luồng bổ sung chứng từ do cán bộ mô phỏng thực hiện, không phải luồng gửi tệp từ tài khoản thí sinh. V2.1 dự kiến lưu trữ lâu dài, V2.2 phân quyền.
