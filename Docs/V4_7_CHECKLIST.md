# V4.7 RC1 — Checklist phiếu và hướng dẫn sửa

## Phạm vi
- Phát triển từ PR #6 (V4.6 RC1, giao diện V5 của nhóm). Không chỉnh CSS, logo, toggle sáng/tối, ExamFormFields và AcademicGrid của thành viên. Candidate.razor thêm panel checklist dùng lớp CSS hiện có; App tải script focus, không đổi giao diện khung.
- CandidateFormChecklist.Inspect nhận CandidateDraft trong bộ nhớ, duyệt danh sách trường, ba năm học và các mảng điểm, trả danh sách FormChecklistItem (bước, tên trường, hướng dẫn, cờ chặn). O(F + Y×S×K) với F số trường, Y=3, S=10, K=4 bảng điểm; bộ nhớ O(E) với E số mục phát hiện. Không truy vấn kho hay dùng thông tin hồ sơ khác. Số lỗi là số mục phát hiện, không phải tỷ lệ trúng tuyển.
- Giữ nhập tự do bước 1–4, kiểm tra toàn phiếu trước bước 5 và khi yêu cầu OTP/nộp. RegistrationRules.Validate và AdmissionWorkspace.SubmitRegistration vẫn là kiểm tra quyết định cuối; lỗi trùng mã định danh và thay đổi phiên bản chỉ kết luận tại nghiệp vụ. Checklist phản ánh quy tắc mẫu, có kiểm thử đối chiếu để tránh lệch. Không biến lưu ý học bạ thiếu cả năm thành điều kiện từ chối hồ sơ.
- Sửa/Xem chuyển bước; script chỉ tìm input theo nhãn hiện có rồi focus. Nếu trường không sửa trực tiếp được (vd. hình dạng mảng kỳ học lỗi), focus tiêu đề checklist và hướng dẫn liên hệ cán bộ. Không sử dụng selector từ dữ liệu nhập hoặc lưu giá trị vào trình duyệt. Khi rời OTP, hủy xác thực cũ.
- PortalChecklist.Suggest dùng chung giữa phiếu nháp và kho chứng từ; gợi ý không đếm chứng từ chưa tải, không tự xác nhận tính hợp lệ. Trường hợp cùng loại chứng từ cho hai mục đích gộp loại nhưng giữ cả hai lưu ý.
- Sửa getter BMI xem trước: trả null khi ngoài phạm vi mẫu hoặc phép chia không biểu diễn được. Không thay đổi thuật toán hay quy tắc hợp lệ.
- Không thêm API, bảng SQL, migration, quyền hoặc tài khoản; giữ cơ chế draft, ETag, FIFO, OCR và lịch sử.

## Kiểm thử và giới hạn
- 11 phương thức MSTest mới: phiếu đủ/rỗng, nhiều lỗi, nhãn trường và lớp, học kỳ thiếu/học kỳ mâu thuẫn, điểm xếp hạng thiếu, IELTS, cam đoan, cấu trúc lỗi, danh sách chứng từ dùng chung, BMI cực đoan.
- Playwright Chromium 390px: reconnect và reload nháp, theme, chặn bước OTP khi ngày sinh/IELTS sai, hướng đúng ô và focus, cảnh báo HK I không chặn, gợi ý chứng từ ưu tiên/IELTS, xác thực OTP và hủy OTP khi trở lại bước trước, xóa nháp. Chạy qua CI sử dụng SQLite tạm riêng.
- Checklist kiểm tra dữ liệu mô hình đã nhận ở server, không kiểm tra mọi chuỗi đang gõ chưa gửi; ô số bị trình duyệt không parse còn là vấn đề tương tác cần thử thêm. Không kiểm định quy chế tuyển sinh thực, chứng từ, chống gian lận hoặc hiệu năng đa cán bộ. Không dùng dữ liệu thật.

## Đề xuất V4.8
Bàn thao tác nhiều cán bộ: chốt quy tắc phân công cùng giảng viên, thiết kế nhận hồ sơ đầu FIFO, quyền giữ/nhả có thời hạn, chống thẩm định trùng, nhật ký nhận/nhả và xử lý khi rớt phiên. Không sửa UI V5 của thành viên; sau đó thống nhất ERD, DBMS và migration cho V5.
