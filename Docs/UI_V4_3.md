# V4.3 — Thiết kế lại giao diện trên V4.2 RC1

## 1. Phân tích và định hướng
Cổng nghiệp vụ cần dễ đọc và thao tác nhanh hơn một landing page. V4.0 dùng nhiều khối bo góc, nền gradient, màu nhấn và tiêu đề kiểu marketing; trên mobile các vùng dữ liệu dài và thanh menu cần tối ưu. V4.3 chọn ngôn ngữ thiết kế hành chính hiện đại: tiết chế, phân cấp rõ, ưu tiên nội dung thực.

Tham chiếu nguyên tắc công khai của design-taste-frontend: https://github.com/Leonxlnx/taste-skill/blob/main/skills/taste-skill/SKILL.md và bản hướng dẫn https://github.com/sickn33/agentic-awesome-skills/blob/main/skills/design-taste-frontend/SKILL.md. Skill không có sẵn trong môi trường này; áp dụng có chọn lọc nguyên tắc chống giao diện rập khuôn, layout, trạng thái tương tác và kiểm tra responsive. Không chạy bộ gate riêng của skill; không chuyển sang React/Tailwind hoặc áp hiệu ứng landing page lên ứng dụng nghiệp vụ.

## 2. Design system
- Nền giấy #f5f4ef; xanh rừng #173c32; nút chính #215743; chữ #25352f; viền #d8ddd4. Màu trạng thái chỉ phục vụ nghiệp vụ.
- Segoe UI / system UI, 15px cơ sở, tiêu đề 25–34px, số liệu tabular; không tải font/CDN ngoài. Georgia chỉ dùng ở phần giới thiệu đăng nhập.
- Lưới 1–2 cột theo không gian; thanh điều hướng trên cùng; nhóm số liệu thành một dải; giảm bóng, gradient, bo góc lớn và nhãn trang trí.
- Responsive: 320, 390, 768, 1024, 1440px. Mobile cuộn ngang menu và bảng, cột form xếp dọc, nút chính đủ lớn; trường nhập 16px.
- Micro-interactions: hover/press ngắn, focus-visible, cuộn để tab đang chọn luôn nhìn thấy, hiệu ứng vào trang đăng nhập nhẹ. Tôn trọng prefers-reduced-motion, không chặn thao tác hoặc thêm animation vô hạn.

## 3. Phạm vi và bảo toàn nghiệp vụ
`theme-v43.css` được tải sau CSS hiện hữu. `ui-v43.js` chỉ quan sát aria-current và cuộn menu; không đọc hoặc sửa hồ sơ, không gọi API. Razor bổ sung thuộc tính truy cập, nhãn và phân cấp hiển thị; AuthPages chỉ đổi HTML hiển thị. Core, schema SQLite, API endpoints, project dependencies, JS nghiệp vụ app.js, MSTest giữ nguyên. Không cần migration.

## 4. Kiểm tra
`Results/V4_3_browser.txt`: 12 nhóm màn hình x 5 kích thước, 60/60 mẫu HTML dựng lại dùng CSS thực tế; kiểm tra tràn trang, nút mobile, điều hướng tab, bàn phím, giảm chuyển động. Đây KHÔNG phải ảnh Blazor chạy thực tế. `Results/V4_3_manifest.txt` ghi đối chiếu byte và mã xử lý sự kiện từ RC1. `node --check` kiểm tra JS mới. Không có .NET SDK nên chưa build hoặc chạy 130 phương thức MSTest. Chạy `NGHIEM_THU_RC1.cmd` trên máy .NET 8 để nghiệm thu. Không dùng dữ liệu thật; OTP mô phỏng giữ nguyên.
