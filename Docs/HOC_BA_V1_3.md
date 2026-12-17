# V1.3 — Đối chiếu học bạ theo kỳ dữ liệu

## Nguồn thiết kế (không đưa thông tin định danh vào dữ liệu mẫu)
- Ảnh 1: bìa học bạ, thông tin học sinh và bảng quá trình học tập; lớp 12 chưa có kết quả cả năm.
- Ảnh 2–3: bảng điểm lớp 10 và 11, gồm HK I, HK II, cả năm, đánh giá lại; có cả môn không học (ô trống) và môn đánh giá Đ/CĐ.
- Ảnh 4: phiếu kết quả học tập HK I lớp 12; có điểm trung bình học kỳ, kết quả học tập/rèn luyện học kỳ. Không phải học bạ cả năm.
- Không ghép các chứng từ của các thí sinh khác nhau. Không sao chép ảnh, tên, mã định danh, điểm thật vào source.

## Cách thử
1. Tổng quan → bắt đầu phiên trống. Phiếu đăng ký → Mẫu mới có HK I lớp 12. Xác thực OTP mô phỏng theo README, nộp phiếu.
2. Hồ sơ hiển thị “Chưa đủ điểm”. Kiểm tra FIFO → nạp dữ liệu giấy tờ mẫu. Mở bảng lớp 12: có điểm HK I giả lập riêng, cột cả năm trống. Xem đối chiếu: dòng kỳ dữ liệu lớp 12 không đạt. Ghi kết quả: Cần bổ sung.
3. Kiểm tra Xếp hạng và Thống kê: hồ sơ này không xuất hiện trong kết quả tính điểm.
4. Hồ sơ → Sửa; khi mô phỏng có đủ kết quả, chuyển lớp 12 sang Cả năm, nhập điểm và kết quả học tập/rèn luyện cả năm, xác thực lại, nộp. Kiểm tra FIFO bằng dữ liệu độc lập. Khi khớp và đủ điểm mẫu, hồ sơ được xếp hạng.
5. Thử thay đổi điểm lớp 10 hoặc bỏ trống một điểm mà học bạ có: hệ thống báo khác.

## Mô hình
SchoolYear có Period và các mảng nullable decimal[10]: Term1Marks, Term2Marks, Marks (cả năm), ReassessmentMarks (tham khảo). Blank/null không phải 0. Kết quả học tập/rèn luyện HK I lưu riêng. Bản mô phỏng chỉ đối chiếu 10 môn trên phiếu 2026, không đối chiếu các môn đánh giá Đ/CĐ hoặc toàn bộ điểm thường xuyên/giữa kỳ/cuối kỳ. Điểm cả năm được nhập từ cột cả năm; không suy ra từ điểm HK I.

Điểm tổng mẫu vẫn dùng ba môn Toán, Vật lí, Hóa học lớp 12, không phải quy chế chính thức. Hồ sơ khớp nhưng không có cả ba môn vẫn có thể được đánh dấu đã kiểm tra về mặt nhất quán, nhưng không xếp hạng. Trường Score1/2/3 và Total cũ là giá trị tương thích kỹ thuật, có thể chứa 0 thay chỗ dữ liệu thiếu; phải dùng HasRankingScores/RankingTotal (null) để nhận diện không đủ điểm. Trong phiếu gốc và chứng từ, các mảng nullable giữ nguyên ô trống.

## CTDL&GT
Mảng theo lớp/môn, duyệt tuần tự đối chiếu từng trường: O(g*m + L) với g lớp, m môn, L tổng độ dài chuỗi; lưu các kết quả kiểm tra tương ứng. FIFO tiếp nhận; Hash Table tra hồ sơ; AVL nhật ký; Merge Sort, Max-Heap và Binary Search chỉ xử lý điểm mẫu hợp lệ ở nghiệp vụ xếp hạng/thống kê. Không thay đổi OTP hoặc cơ chế đối chiếu chứng nhận cũ.

## Giới hạn
Ảnh/PDF chỉ xem trên thiết bị trong trình duyệt; không lưu tệp, không OCR, không xác minh con dấu/chữ ký hoặc quyền ưu tiên pháp lý. Không nhập thông tin thật. Để thử đủ học bạ năm 12 cần trang điểm cả năm và trang xác nhận tổng hợp học tập/rèn luyện của từng năm nếu tách riêng. Mẫu hiện có không chứng minh quy tắc tuyển sinh chính thức.

## Kiểm thử
Bổ sung chín phương thức MSTest: tiếp nhận hồ sơ HK I, phân biệt kỳ, từ chối khai điểm cả năm khi chưa có, bổ sung và kiểm tra lại, điểm bỏ sót, không có Hóa học, thông tin bìa sai, sao chép sâu mảng và chuẩn hóa ký hiệu T/Tốt (cũng hỗ trợ K/Khá, Đ/Đạt, CĐ/Chưa đạt trong demo). Chưa chạy .NET 8/MSTest/Blazor do thiếu SDK.
