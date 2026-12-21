# V4.5.1 RC1 — Khôi phục kết nối
## Thay đổi
Báo cáo người dùng: thỉnh thoảng xuất hiện “Attempting to reconnect to the server”. Đây là trạng thái Blazor mất kết nối tương tác; chưa biết nguyên nhân cụ thể trên máy người dùng. Sử dụng cơ chế reconnect có sẵn, với timeout 60 giây cả hai phía, keep-alive 15 giây, server handshake 30 giây, retention circuit 5 phút (giới hạn framework vẫn giữ). 20 lần thử, khoảng 3 giây giữa lượt, cộng thời gian kết nối. Trạng thái tiếng Việt: đang thử, không tiếp cận được, server từ chối circuit cũ. Thử lại thủ công; không auto-reload hoặc auto-resubmit, xác nhận trước khi reload. Log kết nối không chứa ID hồ sơ, bí mật hoặc nội dung phiếu. Giữ phiên xác thực 30 phút, Core, API, DB và quyền.
Không đảm bảo khôi phục nếu server/crash/circuit đã bị giải phóng hoặc phiên xác thực hết hạn. Dữ liệu đã lưu SQLite giữ nguyên; nháp chỉ giữ nếu cùng circuit khôi phục, chưa triển khai lưu nháp bền vững.
## Chẩn đoán trên Visual Studio
1. Pull commit mới từ nhánh đang dùng. Dừng tiến trình cũ trước khi chạy.
2. Chọn TuyenSinh.Web, thử Ctrl+F5 (không debug), không đóng cửa sổ server. Khi đang nhập, tránh hot reload, sửa code hoặc máy sleep.
3. Nếu gặp lại: ghi thời điểm, trang và thao tác trước khi mất; xem Visual Studio View > Output, chọn ASP.NET Core Web Server hoặc Debug, tìm dòng Blazor connection down / active / circuit closed hay exception. F12 Console/Network có thể giúp bổ sung. Gửi đoạn lỗi đã che mã bí mật, dữ liệu cá nhân.
4. Nếu vẫn đang kết nối lại thì chờ; nếu thất bại chọn thử lại khi server còn chạy. Chỉ reload khi chấp nhận mất nháp; nếu server dừng thì khởi động lại ứng dụng.
## Kiểm thử
Gate hiện có: build Release, MSTest, HTTP/SSR kiểm cả markup và assets reconnect. Kiểm tra browser chủ động đóng WebSocket rồi khôi phục, xác nhận nháp giữ nguyên và không reload. Cần kiểm tra máy thật, mạng lâu dài và OCR; không xem các kiểm thử là chứng minh đã xử lý mọi nguyên nhân gây disconnect.
Tài liệu: https://learn.microsoft.com/aspnet/core/blazor/fundamentals/signalr?view=aspnetcore-8.0 ; https://learn.microsoft.com/aspnet/core/blazor/fundamentals/handle-errors?view=aspnetcore-8.0
## Bản tiếp theo
V4.6: checklist, chỉ lỗi từng bước, xác nhận rời trang; thiết kế lưu nháp bền vững an toàn có thời hạn, không đưa hồ sơ vào localStorage một cách tùy tiện.
