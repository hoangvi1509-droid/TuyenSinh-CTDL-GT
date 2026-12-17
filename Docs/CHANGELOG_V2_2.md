# V2.2 — Đăng nhập, phân quyền và cổng thí sinh cơ bản
- Bốn tài khoản demo, ba vai trò Candidate/Staff/Admin, phiên cookie, CSRF login/logout, giới hạn login.
- CandidateWorkspace chỉ cho thao tác trên mã và điện thoại được gán. Cổng thí sinh nhập phiếu, OTP, đính kèm chứng từ, xem trạng thái/lịch sử và nộp lại sau yêu cầu bổ sung.
- Cổng cán bộ giữ 9 chức năng cũ, không sửa trực tiếp phiếu dành riêng cho hai tài khoản. Admin riêng quyền reset và xuất toàn bộ JSON. Chứng từ có kiểm tra quyền khi đọc/ghi và OCR.
- SQLite v22 riêng; không tự di trú v21. Core, schema SQLite và 76 test cũ giữ nguyên từng byte.
- Bổ sung 11 test C#, script kiểm tra tĩnh và HTTP runtime. Chưa chạy .NET, không dùng cho dữ liệu thật.
