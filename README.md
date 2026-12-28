# Hệ thống quản lý hồ sơ tuyển sinh — V5.4
Học viện Kỹ thuật và Công nghệ An ninh — bài tập lớn CTDL&GT, 10 thành viên. Sản phẩm mô phỏng độc lập, không phải cổng chính thức. Không nhập dữ liệu cá nhân thật. Mẫu phiếu, số điện thoại, điểm và diện ưu tiên đều giả lập.

## Chạy
Visual Studio 2022 + workload ASP.NET and web development + .NET 8 SDK. Mở `TuyenSinh.sln`, chọn `TuyenSinh.Web` làm startup project, F5. Hoặc `dotnet run --project TuyenSinh.Web` (launch profile http://localhost:5217). `NGHIEM_THU.cmd` build Release và chạy MSTest (156 phương thức kiểm thử).

## V5.0 — Giao diện mới, đăng ký thí sinh, tài khoản cán bộ
- **Giao diện (V9 "Signal"):** màu lấy theo logo Học viện: xanh cobalt cho khung (thanh bên, khung tổng quan), xanh dương tươi cho nút thao tác, điểm nhấn aqua và cam hổ phách; màu trạng thái chỉ dùng cho trạng thái hồ sơ (xanh dương chờ kiểm tra, đỏ cần bổ sung, xanh lá đã kiểm tra, xám đã lưu trữ). Biểu tượng một màu, mã hồ sơ và số liệu dùng font JetBrains Mono. Khung Tổng quan vẽ hàng chờ FIFO thật dưới dạng danh sách liên kết; trang đăng nhập và cổng thí sinh có hình cây AVL tìm khóa 60. Toàn bộ CSS ở `wwwroot/site.css`; chế độ sáng/tối chỉ đổi biến màu (`html[data-theme="dark"]`, tự theo chế độ sáng/tối của thiết bị, nút chuyển trong `theme-toggle.js` để tạm đổi tay). Thuật ngữ CTDL&GT hiện thành nhãn nhỏ cạnh chữ.
- **Thí sinh tự đăng ký:** trang `/register` (liên kết ở trang đăng nhập). Mỗi tài khoản mới được cấp mã hồ sơ riêng `HS-TS003`, `HS-TS004`… và số điện thoại mô phỏng `0900000003`; không thu số điện thoại thật. Đăng ký xong được đăng nhập ngay.
- **Tài khoản cán bộ:** cán bộ không tự đăng ký. Quản trị viên vào tab **Tài khoản** để tạo tài khoản cán bộ (có nút tạo mật khẩu ngẫu nhiên), xem danh sách và khóa/mở khóa tài khoản. Tài khoản bị khóa bị đăng xuất ngay; hồ sơ vẫn giữ. Bốn tài khoản mẫu bên dưới không khóa được.
- **Lưu trữ:** bảng `accounts` trong cùng tệp SQLite, chỉ lưu muối + băm PBKDF2-SHA256 (210.000 vòng), không lưu mật khẩu. "Xóa toàn bộ dữ liệu mẫu" không xóa tài khoản. Tên đăng nhập 3–32 ký tự (chữ thường không dấu, số, `. _ -`); mật khẩu ≥ 8 ký tự, có chữ và số, không chứa tên đăng nhập. Trang đăng ký giới hạn 6 lần gửi / 10 phút, tối đa 500 tài khoản.
- **Kiểm thử:** thêm `TuyenSinh.Tests/AccountTests.cs` (8 phương thức). `Tools/check_http_v22.py` cập nhật theo nhãn nút mới ("Tải bản sao lưu", "Xóa toàn bộ dữ liệu mẫu").

## V5.3 — Giao diện chỉ phục vụ tuyển sinh
Sản phẩm dành cho thí sinh và cán bộ tuyển sinh, nên giao diện không còn nội dung học phần CTDL&GT. Các cấu trúc dữ liệu vẫn chạy bên trong `TuyenSinh.Core` nhưng không hiện ra ngoài.
- Bỏ tab **Học thuật toán** và **Đo tốc độ** (xóa `LearningLabView.razor`, `ExperimentLabView.razor`, `LabTreeView.razor`, CSS và hàm xuất CSV tương ứng). Đường dẫn cũ `?tab=hoc-thuat-toan`, `?tab=do-toc-do` tự về Tổng quan.
- Bỏ khung "các bước chuyển trạng thái (đồ thị, BFS)" và bảng "Cấu trúc dữ liệu dùng trong hệ thống".
- Bỏ mọi nhãn thuật ngữ (FIFO, Hash Table, Binary Search, Trie, Max-Heap, Cây AVL, Merge Sort…). Ô tìm kiếm còn hai cách: "Đúng mã hồ sơ" và "Họ tên hoặc tên gọi".
- Thay hình cây AVL ở Tổng quan (khi hàng chờ trống) và ở Cổng thí sinh bằng hình hồ sơ đi qua 3 bước: nộp phiếu, kiểm tra, xét tuyển. Khối hàng chờ ghi "Hàng chờ kiểm tra / Kiểm tra tiếp theo" thay cho "FIFO / dequeue()".
- Chân trang và trang đăng nhập không còn ghi tên môn học; nhật ký ghi "về cuối hàng chờ" thay cho "về cuối FIFO".
- `TuyenSinh.Core/LearningLab.cs`, `ExperimentLab.cs` và test của chúng vẫn giữ lại để nhóm dùng khi vấn đáp. Hai script cũ `Tools/check_v30.py`, `Tools/check_v31.py` (không chạy trong CI) kiểm các tab đã bỏ nên không còn dùng được.

## V5.2 — Sửa logic nghiệp vụ cho đúng đề tài
- **Điểm xét tuyển theo tổ hợp** (`TuyenSinh.Core/AdmissionScoring.cs`): trước đây tổng điểm luôn là Toán + Lý + Hóa lớp 12, bỏ qua tổ hợp thí sinh khai. Nay điểm môn = trung bình điểm cả năm lớp 10, 11, 12; điểm 3 môn = tổng ba môn của tổ hợp đã chọn (A00, A01, B00, C00, D01). Thiếu điểm cả năm của một môn ở một năm thì hồ sơ không xếp hạng (không coi là 0).
- **Cộng điểm ưu tiên**: khu vực (KV1 +0,75; KV2-NT +0,5; KV2 +0,25; KV3 0) và đối tượng (gia đình liệt sĩ/diện A +2; diện B +1). Khi điểm 3 môn ≥ 22,5 thì điểm ưu tiên giảm dần: [(30 − điểm 3 môn)/7,5] × mức ưu tiên. Điểm xét tuyển = điểm 3 môn + điểm ưu tiên.
- **Bỏ "Nhóm A/B/C"**: nhóm xếp hạng của phiếu 2026 chính là tổ hợp. Bảng xếp hạng chọn một tổ hợp hoặc "Tất cả tổ hợp"; hiện điểm 3 môn, điểm ưu tiên, điểm xét tuyển. Bằng điểm thì môn đầu của tổ hợp cao hơn đứng trước, sau đó theo mã. Hồ sơ mẫu V1.0 cũ vẫn giữ nhóm cũ.
- **Server tự tính điểm**: điểm, tổ hợp và trường lớp 12 luôn suy ra từ phiếu, không lấy từ trình duyệt. Tổ hợp và khu vực ưu tiên chọn từ danh sách; phiếu mới có giá trị ngoài danh sách bị từ chối. Khi nạp kho cũ, điểm và tổ hợp được tính lại, không từ chối dữ liệu đã lưu.
- **Xác thực trước khi gửi OTP bằng mật khẩu thật**: bỏ mật khẩu cố định `Demo@12345` hiện trên trang. Cán bộ nhập mật khẩu tài khoản của chính mình; thí sinh nhập lại mật khẩu đăng nhập ở bước 5. Nhập phiếu mới với mã đã tồn tại bị báo ngay khi lấy OTP.
- **CTDL dùng đúng vai trò**: Trie tên giữ suốt phiên và cập nhật khi thêm/sửa (có `NameTrie.Remove`), không dựng lại mỗi lần gõ; tìm không phân biệt dấu và theo cả tên gọi ("an" tìm được "Nguyễn Văn An"). Binary Search tra mã và đếm khoảng điểm dùng mảng đã sắp sẵn, chỉ sắp lại khi dữ liệu đổi (sắp một lần, tra nhiều lần).
- **Kiểm thử**: thêm `TuyenSinh.Tests/AdmissionScoringTests.cs` (8 phương thức) và 1 phương thức trong `AccountTests.cs`; tổng 153. `Tools/acceptance_rc1.py` đạt (Build + MSTest + HTTP/SSR).

## V5.4 — AI chạy ngay trên máy (Ollama)
Khung **Tự điền từ ảnh học bạ** đọc được ảnh bằng một mô hình AI chạy trên chính máy tính, không cần Internet, không cần API key và ảnh không rời khỏi máy.
- **Cài đặt**: tải Ollama tại https://ollama.com/download, cài xong mở cửa sổ lệnh và chạy `ollama pull qwen2.5vl:7b` (khoảng 6 GB, nên có từ 16 GB RAM). Máy 8 GB RAM dùng `qwen2.5vl:3b` và khai báo `Ai:LocalModel` như dưới.
- **Tự nhận**: khi Ollama đang chạy và đã có mô hình, khung tự điền ghi “Ảnh được đọc bằng AI chạy ngay trên máy này”. Không cần sửa code.
- **Thứ tự dùng**: AI Claude (nếu có API key và người dùng đánh dấu đồng ý) → AI trên máy (Ollama) → Tesseract. AI trên máy lỗi (chưa tải mô hình, thiếu RAM, Ollama tắt) thì Tesseract đọc thay và hiện lý do.
- **Cấu hình** (user-secrets hoặc biến môi trường, ví dụ `Ai__LocalModel`): `Ai:LocalModel` tên mô hình (mặc định `qwen2.5vl:7b`, đặt `off` để tắt), `Ai:OllamaUrl` (mặc định `http://localhost:11434`).
- **Cách gọi**: `POST /api/chat` của Ollama với ảnh base64, `format` là cùng JSON schema đã dùng cho Claude, `temperature` 0. Kết quả qua cùng bộ kiểm tra (thang 0–10, xếp loại, lớp, trang học kỳ), ô dưới ngưỡng tin cậy tô đỏ.
- **Lưu ý**: mô hình nhỏ tự chấm độ tin cậy kém chính xác hơn Claude, nên luôn có thêm lời nhắc so từng ô với ảnh. Máy không có GPU có thể mất 1–3 phút cho mỗi ảnh; lần đọc đầu chậm hơn vì phải nạp mô hình vào RAM.
- **Kiểm thử**: thêm 3 phương thức trong `AutoFillTests.cs` (máy chủ Ollama giả): đọc đúng, chỉ gọi localhost, có schema; nhận/không nhận mô hình, tắt bằng `off`; lỗi thiếu mô hình và thiếu RAM thành câu dễ hiểu.

## V5.3 — Đọc ảnh học bạ bằng Tesseract và AI Claude
Khung **Tự điền từ ảnh học bạ** trong mục Nhập phiếu chạy được với Tesseract trên máy, không cần API key và không gửi ảnh ra ngoài.
- **Cài đặt**: chỉ cần cài Tesseract 5. Ứng dụng tìm theo thứ tự `Ocr__Tesseract`, PATH, rồi `C:\Program Files\Tesseract-OCR`. Gói ngôn ngữ `vie` và `eng` (tessdata_fast, giấy phép Apache 2.0) đi kèm trong `TuyenSinh.Web/tessdata`, không cần tải thêm.
- **Bảng có đường kẻ ô**: chuyển từ `--psm 6` sang `--psm 4`; nhận tiêu đề một dòng (`HK I`, `HKII`, `Học kỳ I`, `Cả năm`, `CN`), ảnh nghiêng nhẹ, tên môn sai một ký tự (Vật lý, Địa lý).
- **Tô đỏ chặt hơn**: hai ô có cùng điểm thì lấy độ tin cậy thấp nhất, trước đây lấy cao nhất nên có thể che mất ô đáng ngờ.
- **Giới hạn**: chỉ điền điểm cả năm; ảnh mờ, chữ viết tay hoặc ảnh quá nhỏ có thể thiếu môn. Luôn so lại với ảnh gốc.
- **Thử nhanh**: chọn `Data/OcrDemo/Bang_KeO_gia_lap.png`, lớp 12. Sinh học trong ảnh là 7,4 nhưng máy đọc thành 1,4 và tô đỏ để người dùng sửa.
- **AI Claude**: dùng SDK chính thức `Anthropic` 13.25.0 thay cho lời gọi HTTP viết tay (bản cũ gửi `temperature`, API hiện từ chối). Kết quả theo JSON schema; AI đọc thêm tên trường, khu vực, mã tỉnh, mã trường, xếp loại. Cần API key (xem V5.1) và người dùng phải đánh dấu đồng ý cho từng phiên.
- **AI lỗi thì có Tesseract**: hết tiền, sai key, mất mạng hoặc trả lời dở dang thì tự chuyển sang Tesseract và hiện lý do.
- **Kiểm thử**: `TuyenSinh.Tests/LocalTesseractTests.cs` (7 phương thức). Phương thức chạy Tesseract thật tự bỏ qua khi máy không cài.

## V5.1 — Tự điền bảng điểm từ ảnh (AI)
Trong mục **Quá trình học THPT** của phiếu (trang cán bộ "Nhập phiếu" và bước 3 của thí sinh) có khung **Tự điền từ ảnh học bạ**: chọn lớp, chọn ảnh một trang học bạ (JPG/PNG/WebP), bấm **Đọc ảnh và điền**. Giá trị chỉ được điền vào phiếu nháp; người dùng vẫn phải kiểm tra và nộp bằng OTP như cũ.
- **Hai chế độ đọc** (`TuyenSinh.Web/Services/TranscriptAutoFill.cs`):
  - *AI Claude (đám mây)*: chỉ dùng khi đã đặt API key **và** người dùng đánh dấu ô đồng ý gửi ảnh. Ảnh tối đa 5 MB. AI trả về JSON gồm giá trị và độ tin cậy cho từng ô (tên trường, khu vực, mã tỉnh, mã trường, học tập, rèn luyện, 10 môn — chỉ cột *Cả năm*).
  - *Tesseract trên máy*: khi không có key hoặc không đồng ý. Dùng `GradeTableOcr.ExtractAnnualTable` và độ tin cậy từng chữ của Tesseract; chỉ điền điểm các môn.
- **Ô tô đỏ** = máy chưa chắc chắn: độ tin cậy dưới 85% (đổi bằng `Ai:ConfidenceThreshold`), xếp loại lạ, điểm có hơn 1 chữ số thập phân (làm tròn lên), ảnh có vẻ là lớp khác lớp đã chọn hoặc là phiếu học kỳ. Di chuột vào ô để xem lý do. Ô sửa xong tự hết đỏ; nút **Đã kiểm tra, bỏ tô màu** xác nhận phần còn lại. Điểm ngoài 0–10 hoặc không phải số bị bỏ qua, không điền.
- **Cấu hình API key** (không lưu trong mã nguồn): trên Windows mở cmd và chạy `setx ANTHROPIC_API_KEY "sk-ant-..."`, rồi mở lại Visual Studio/terminal. Tùy chọn: `Ai__Model` (mặc định `claude-sonnet-5-5`), `Ai__ConfidenceThreshold` (mặc định `0.85`). Mỗi lần đọc bằng AI tính phí theo tài khoản Anthropic; giới hạn 20 ảnh mỗi lần làm việc và 2 lượt đọc cùng lúc.
- **Kiểm thử:** `TuyenSinh.Tests/AutoFillTests.cs` (8 phương thức, dùng máy chủ AI giả, không cần mạng).

## V4.3 — Thiết kế lại giao diện
Bản chỉ thay đổi UI trên V4.2 RC1; giữ nguyên Core, API, phân quyền, SQLite, OTP, OCR, các kiểm thử C#. Xem `Docs/UI_V4_3.md` và `Results/V4_3_browser.txt`. Chưa nghiệm thu .NET; dùng `NGHIEM_THU_RC1.cmd` để chạy gate tích hợp.

## V4.2 RC1 — Nghiệm thu tích hợp (chưa đạt gate)
Thêm `NGHIEM_THU_RC1.cmd` và `Tools/acceptance_rc1.py`: Build Release, MSTest có TRX, HTTP/SSR trên kho SQLite tạm riêng, log từng bước; không ảnh hưởng kho thường. 3 phương thức kiểm thử tích hợp mới (130 tổng), giữ nguyên Core và schema. Cổng thí sinh ràng buộc nội dung phiếu lúc lấy OTP. Xem `Docs/ACCEPTANCE_V4_2_RC1.md` và `Results/V4_2_RC1_static.txt`. Môi trường đóng gói thiếu .NET SDK; chưa chạy Build, MSTest, HTTP hoặc Blazor thực tế. Chưa phải Final.

## V4.1 — Rà soát và sửa lỗi nghiệp vụ
Không mở rộng chức năng. Kiểm tra trùng căn cước mẫu, cách ly bản sao dữ liệu, đối chiếu lại kết quả thẩm định khi nạp kho, kiểm tra cấu trúc bảng điểm, gắn OTP cán bộ với nội dung phiếu và xử lý trạng thái chưa lưu. Thêm 11 phương thức MSTest (127 tổng). Xem `Docs/AUDIT_V4_1.md`, `Results/V4_1_static.txt`. Kho SQLite v22 hợp lệ được giữ nguyên; sao lưu trước khi chạy. Kho có dữ liệu vi phạm bất biến mới bị từ chối, không xóa tự động. Chưa chạy .NET SDK; OTP và giấy tờ vẫn chỉ là mô phỏng.

## V4.0 — Giao diện cổng tuyển sinh
Bản này chỉ cải tiến tầng trình bày: màu xanh navy – xanh ngọc, 10 chức năng trên thanh điều hướng, dashboard, trạng thái lưu SQLite, phiếu đăng ký 5 bước, bàn đối chiếu OCR, bảng biểu và phòng CTDL&GT. Màn hình đăng nhập có bố cục hai vùng, co về một cột trên thiết bị nhỏ. Giữ nguyên Core, SQLite v22, tài khoản, OTP, OCR và 116 phương thức MSTest. Tắt bản cũ trước khi chạy bản mới; không tự xóa hoặc di trú kho. Chưa chạy .NET SDK, Build/MSTest/Blazor runtime cần nghiệm thu trên Visual Studio. Xem `Docs/UI_V4_0.md` và `Results/V4_0_browser.txt` (25 bố cục HTML tái dựng, không phải runtime).

## V3.1 — Phòng thực nghiệm giải thuật
Đăng nhập cán bộ/admin → Thực nghiệm. Chọn 1–20.000 hồ sơ, 1–500 truy vấn, seed, 3/5/7 lượt và một trong bốn kịch bản. So sánh Merge Sort, Quick Sort, Heap Sort; Linear Search, Binary Search và Hash Table. Đo bằng Stopwatch, trung vị, đếm phép so sánh riêng, kiểm chứng kết quả, xuất CSV từng lượt. Không dùng dữ liệu thật hoặc thay đổi kho SQLite. Xem `Docs/EXPERIMENT_V3_1.md`. 116 phương thức MSTest (105 cũ + 11 mới), chưa thực thi .NET trong môi trường đóng gói.

## V3.0 — Phòng học CTDL&GT
Đăng nhập cán bộ hoặc admin, chọn CTDL & GT. Có 10 chuyên đề theo đề xuất phân công: Linked List, Circular Queue, Hash Table, Trie, Merge Sort, Binary Search, Max-Heap, Top K, AVL Tree, Graph/BFS. Mỗi chủ đề có kiến thức, Big-O, ví dụ nhập liệu và phát lại từng bước. Phòng học chạy cấu trúc Core trên dữ liệu giả lập riêng, không đọc/ghi SQLite hoặc hồ sơ thật. Giữ cổng thí sinh, OTP, OCR, phân quyền và đường dẫn SQLite v22; chỉ thêm callback nội bộ và hình ảnh trạng thái cho học tập. Xem `Docs/LEARNING_V3_0.md` và `Results/V3_0_static.txt`, `Results/V3_0_browser.txt`.

105 phương thức MSTest hiện có (92 cũ + 13 mới), chưa chạy vì không có .NET SDK. Kiểm tra tĩnh, SQLite bằng Python và mẫu HTML Chromium không thay thế nghiệm thu C#/Blazor.

## V2.3 — Cổng thí sinh và bàn điều hành
Giữ nguyên tài khoản, quyền và đường dẫn kho SQLite `v22` của V2.2. Tắt tiến trình V2.2 trước khi mở V2.3; sao lưu database khi không có tiến trình sử dụng nếu cần. Không đổi schema, không di trú hoặc xóa dữ liệu tự động.
- Thí sinh: nhập phiếu qua 5 bước, giữ nháp khi chuyển bước; kiểm tra trước khi mở OTP, quay lại từ bước 5 hủy OTP cũ. Chỉ nộp qua service xác thực sẵn có. Không lưu nháp lâu dài.
- Tiến độ: hiển thị trạng thái và sai lệch lần thẩm định gần nhất khi cần bổ sung. Nhấn Nạp lại tiến độ sau khi cán bộ thao tác; không push notification. Khi đang nhập nháp, hủy hoặc nộp trước khi nạp lại.
- Checklist kho chứng từ: gợi ý bìa học bạ, lớp 10–12, giấy ưu tiên và chứng chỉ nếu khai. Đếm loại có tệp hiện hành, không phải xác nhận đủ điều kiện; bản cũ vẫn giữ. Chỉ nộp tệp giả lập hoặc ẩn danh.
- Cán bộ: xem hồ sơ đầu FIFO, 5 mã đầu hàng, số hồ sơ cần bổ sung và lối tắt; không thẩm định vượt hàng. Admin có khu tổng hợp quản trị, không cấp quyền mới.
Xem `Docs/PORTAL_V2_3.md`. Kiểm tra tĩnh/SQL và mẫu bố cục Chromium đã chạy; 92 MSTest mới/cũ chưa chạy do thiếu .NET SDK.

## V2.2 — Đăng nhập và phân quyền (nền tảng được giữ nguyên)
Mở http://localhost:5217 (tự chuyển sang /login). Bốn tài khoản chỉ phục vụ demo:

| Tài khoản | Mật khẩu demo | Vai trò |
|---|---|---|
| thisinh01 | ThiSinh01!Demo | Thí sinh, mã HS-TS01, điện thoại 0900000001 |
| thisinh02 | ThiSinh02!Demo | Thí sinh, mã HS-TS02, điện thoại 0900000002 |
| canbo | CanBo!Demo22 | Cán bộ tuyển sinh |
| admin | QuanTri!Demo22 | Quản trị viên |

Ngoài bốn tài khoản mẫu, thí sinh có thể tự tạo tài khoản tại `/register`; tài khoản cán bộ do quản trị viên tạo trong tab **Tài khoản** (xem V5.0).

Thí sinh đăng nhập, nộp phiếu 2026 với OTP mẫu, tải chứng từ, xem tiến độ/lịch sử riêng, sửa phiếu khi cần bổ sung và nộp lại. Cán bộ sử dụng 9 mục nghiệp vụ cũ để thẩm định FIFO/OCR, quản lý hồ sơ, xếp hạng và thống kê. Quản trị viên có thêm xuất toàn bộ JSON và đặt lại kho (xác nhận trước khi xóa). Không sửa phiếu đã gán tài khoản thí sinh từ cổng cán bộ. Cán bộ có thể tiếp nhận hồ sơ mẫu ngoài hai mã dành riêng.

**Kho V2.2 là kho SQLite riêng:** `%LOCALAPPDATA%/TuyenSinhBTL/v22/admissions.sqlite3`. Khi chạy lần đầu tạo 36 hồ sơ demo; kho V2.1 không tự di trú, không ghi đè. Chọn `admin` → Bắt đầu phiên trống nếu muốn demo hai thí sinh mà không có hàng đợi mẫu trước. Thoát đăng nhập để đổi tài khoản; dùng các profile/trình duyệt khác nhau nếu demo đồng thời. Nạp lại dữ liệu sau khi tài khoản khác cập nhật.

Xem `Docs/AUTH_V2_2.md` về quyền, phiên, hạn chế, kịch bản kiểm thử. V2.2 dùng cookie xác thực và kiểm tra quyền phía máy chủ, nhưng tài khoản cố định, OTP cùng giao diện, HTTP loopback, DB không mã hóa: **không triển khai thật**. Không có đăng ký tài khoản hoặc đặt lại mật khẩu. Chưa nghiệm thu .NET/Blazor.

## Demo ba yêu cầu mới (luồng cán bộ/kho mẫu từ V2.1)
1. Đăng nhập admin → Tổng quan → Bắt đầu phiên trống → xác nhận (xóa cả kho SQLite demo gồm tệp và OCR; sao lưu DB trước nếu cần). Hoặc giữ 36 hồ sơ mẫu V1.0; xử lý các hồ sơ cũ đứng trước theo FIFO.
2. Phiếu đăng ký dự thi → Điền phiếu mẫu. Có thể sửa các trường giả lập, chọn số điện thoại mẫu.
3. Nhập mật khẩu demo `Demo@12345` → Xác thực mật khẩu và gửi OTP mẫu → đọc mã sáu số tại hộp SMS mô phỏng → nhập mã → Xác nhận OTP → Nộp phiếu. OTP có hạn 3 phút, 5 lần thử cho mỗi mã, gửi lại sau 30 giây trong cùng đối tượng xác thực; mã dùng một lần. Đổi mã hồ sơ hoặc số điện thoại sang giá trị khác không dùng được xác thực cũ. Đây là mô phỏng quy trình, không phải đăng nhập bảo mật; đặt lại phiếu tạo đối tượng xác thực mới.
4. Kiểm tra FIFO → Nạp dữ liệu giấy tờ mẫu (có thể chưa đủ) hoặc nhập độc lập dữ liệu học bạ và chứng nhận. Xem đối chiếu (không sửa trạng thái); Ghi kết quả kiểm tra (cập nhật trạng thái). Thử sửa điểm trên học bạ 8 thành 7 để thấy sai lệch. Nếu khai ưu tiên mà thiếu chứng nhận thì cần bổ sung. Nếu không khai ưu tiên, chứng nhận không bắt buộc; nếu có chứng nhận ngoài khai báo, cần làm rõ.
5. Hồ sơ → Sửa phiếu sai, xác thực lại và nộp; phiếu về cuối FIFO, kết quả hiện hành được xóa nhưng lịch sử vẫn giữ. Hồ sơ → Tiến độ / đối chiếu để xem các lần thẩm định đã lưu. Xếp hạng chỉ xét hồ sơ đã kiểm tra.

## CTDL&GT
Giữ nguyên danh sách liên kết, bảng băm, Circular Queue, Trie, Merge Sort, Binary Search, Max-Heap, AVL, Graph/BFS. Đối chiếu mới dùng mảng kết quả, duyệt tuần tự từng trường và chuẩn hóa chuỗi Unicode NFC, khoảng trắng, chữ hoa/thường (không bỏ dấu tiếng Việt); điểm so sánh decimal chính xác. Với k trường và L tổng ký tự, chi phí O(k+L), bộ nhớ O(k+L) cho kết quả. OTP dùng RandomNumberGenerator của .NET vì đây là primitive bảo mật, không phải thuật toán CTDL cần tự cài.

## Giới hạn
Không SMS thật, tài khoản thật, xác minh chữ ký hoặc chứng nhận từ cơ quan cấp. Hộp SMS hiện trên cùng giao diện nhằm trình diễn, nên không phải 2FA thực tế. Các hồ sơ mẫu V1.0 giữ kiểm tra cờ giấy tờ; phiếu mới bắt buộc xác thực và đối chiếu chi tiết. Dữ liệu nghiệp vụ đã ghi, chứng từ và OCR lưu SQLite cục bộ; phiếu đang nhập và OTP chỉ trong bộ nhớ. Xuất JSON chỉ chứa dữ liệu nghiệp vụ, không chứa tệp, OCR, OTP/mật khẩu. DB chưa mã hóa; không dùng dữ liệu thật. Không dùng cho tuyển sinh thật. Chưa có biểu mẫu/quy chế chính thức của Học viện. Chưa chạy Build/MSTest/Blazor vì không có .NET SDK trong môi trường đóng gói.

## Tệp mới
`TuyenSinh.Core/Registration.cs`: quy tắc phiếu, OTP mô phỏng, đối chiếu; `TuyenSinh.Tests/RegistrationTests.cs`: 10 phương thức kiểm thử; `Docs/YE_U_CAU_V1_1.md`: mô tả và phân công bổ sung.

## V1.2
Xem [hướng dẫn phiếu 2026](Docs/PHIEU_2026_V1_2.md). Bổ sung phiếu chi tiết, học bạ ba năm, giấy gia đình liệt sĩ/Bằng Tổ quốc ghi công và IELTS. Tệp xem cục bộ, chưa OCR; chỉ dùng mẫu đã ẩn danh.

## V1.3 — Học bạ theo mẫu thực tế
Xem `Docs/HOC_BA_V1_3.md`. Hỗ trợ hồ sơ mới có kết quả HK I lớp 12; lưu kết quả cần bổ sung, không xếp hạng cho đến khi có đủ dữ liệu và đã đối chiếu. Học bạ chia trang thông tin, bảng điểm từng lớp, trang tổng hợp. Xem tệp cục bộ, nhập thủ công; không có OCR, không tải hoặc lưu ảnh/PDF trên máy chủ.

## V1.4 — OCR hỗ trợ đối chiếu
Xem `Docs/OCR_V1_4.md`. Tích hợp Tesseract cục bộ và Poppler tùy chọn để đọc một trang PDF. Gợi ý trường từ OCR/văn bản chỉnh sửa, phải chọn và áp dụng thủ công. Bảng điểm phức tạp cần chuẩn hóa dòng trước; không xác minh pháp lý. Không lưu tệp lâu dài. Các giới hạn “không OCR, không tải ảnh/PDF” ở phần V1.3 và trước đó mô tả phiên bản cũ; V1.4 gửi tệp tạm tới máy chạy Blazor khi người dùng nhấn Đọc OCR. Chỉ dùng dữ liệu mẫu, không triển khai công khai.

## V1.5 — Đọc bảng điểm theo tọa độ
Xem `Docs/OCR_V1_5.md`. Bàn đối chiếu ảnh và gợi ý, tệp chọn một lần, TSV theo vị trí cột và hai ảnh demo. Các gợi ý phải được xác nhận thủ công. Không thay đổi thuật toán xét điểm/xếp hạng hay nghiệp vụ cũ.

## V2.0 — Quy trình thẩm định và bổ sung
Xem `Docs/THAM_DINH_V2_0.md`. Thêm mục Bổ sung & tiến độ, lưu phiên bản phiếu, kết quả từng lần thẩm định, nhật ký riêng, yêu cầu bổ sung và đưa lại FIFO. Bổ sung chứng từ chỉ ghi nhận ghi chú trong phiên; phải đối chiếu lại đầy đủ khi đến lượt. Chỉnh phiếu vẫn cần OTP mẫu mới. Không lưu bản scan dài hạn, chưa có database hoặc phân quyền thật.

## V2.1 — SQLite và kho chứng từ
Xem `Docs/SQLITE_V2_1.md` để biết vị trí DB, giới hạn, hướng dẫn lưu/nạp lại, xử lý xung đột, đính kèm tệp và OCR đã lưu. Các mô tả "không lưu lâu dài" ở phần lịch sử V2.0 trở về trước chỉ áp dụng cho các bản cũ. SQLite lưu bản chụp nghiệp vụ và BLOB; thuật toán Core vẫn tự cài đặt.

## Kiểm tra V2.2
`python Tools/check_v22.py` kiểm tra tĩnh/fixture/SQLite tham chiếu. `NGHIEM_THU.cmd` chạy build/test .NET. Sau khi chạy web, `python Tools/check_http_v22.py` kiểm tra HTTP/SSR phân quyền, CSRF và đăng xuất (không sửa hồ sơ). Kiểm tra tương tác theo Docs/AUTH_V2_2.md.
