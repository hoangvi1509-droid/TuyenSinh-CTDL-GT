# Hệ thống quản lý hồ sơ tuyển sinh — V12.0.3 — Xét tuyển và nhập học (mô phỏng)

**Bản diễn tập với dữ liệu giả lập.** [Khắc phục và chẩn đoán OCR Windows V9.1.1](Docs/V9_1_1_OCR.md). [Tích hợp V9.1 và đánh giá từng commit của John Thanh](Docs/V9_1_INTEGRATION.md). Xem [hướng dẫn nghiệm thu và dừng thử](Docs/V9_0.md).

| Phiên bản | Thao tác chính |
|---|---|
| [V8.1](Docs/V8_1.md) | Nộp đồng thời và kiểm tra biên nhận |
| [V8.2](Docs/V8_2.md) | Lập lịch sao lưu và phục hồi vào kho riêng |
| [V8.3](Docs/V8_3.md) | Đọc điểm hai học kỳ và cả năm ở bước 3 |
| [V8.4](Docs/V8_4.md) | Xem vị trí các ô điểm chênh lệch trên ảnh |
| [V8.5](Docs/V8_5.md) | Mở bảng điều hành trong Thống kê |

[Chạy thử HTTPS trong mạng nội bộ](Docs/V8_0.md)

[Thử tải 10.000 đến 100.000 hồ sơ](Docs/V7_9.md)

[Thẩm định hai cấp theo đợt](Docs/V7_8.md)

[Phân công tự động theo tải và FIFO](Docs/V7_7.md)

[Cảnh báo có căn cứ khi thẩm định](Docs/V7_6.md)

## V12.0.3 · Giao diện nghiệp vụ tuyển sinh

Tiếp nối chủ đích của commit `26188d51` (bỏ nội dung CTDL khỏi giao diện), cổng cán bộ/quản trị chỉ còn các chức năng nghiệp vụ. Không còn tab học thuật toán, đo tốc độ, minh họa đồ thị hay mô hình cây ở mục Xét tuyển. Các thuật toán Core, mã thực nghiệm, tài liệu kỹ thuật và MSTest vẫn được giữ lại; chạy `dotnet test TuyenSinh.sln -c Release` khi cần kiểm chứng. Các chỉ dẫn mở phòng học/thực nghiệm trong lịch sử phiên bản phía dưới là của giao diện cũ.

Dùng cách gọi nghiệp vụ như hàng chờ, tra cứu mã, lọc điểm, nhật ký hoạt động và xét tuyển. Mục **Xếp hạng mẫu** cũ được đổi tên thành **Xét tuyển**. Mục đích chỉ thay đổi trình bày, không đổi quy tắc, quyền, dữ liệu hoặc cửa sổ kiểm tra chứng từ của V12.0.2. Đây vẫn là bản thử nghiệm với dữ liệu giả lập, không phải cổng tuyển sinh chính thức.

## Tích hợp V12.0 với giao diện và quy tắc tính điểm của nhóm

Phiếu 2026 chọn A00, A01, B00, C00 hoặc D01. Mỗi môn lấy trung bình ba năm, làm tròn hai chữ số. Điểm ưu tiên mẫu gồm khu vực và đối tượng, giảm dần từ 22,5. Thiếu bất kỳ điểm cả năm nào trong tổ hợp thì chưa xếp hạng. Khi bằng điểm xét tuyển, so môn đầu rồi mã hồ sơ. Các quy tắc này chỉ dùng để diễn tập. Những lần xét đã công bố vẫn giữ số liệu tại thời điểm chốt.

Tesseract dùng gói vie và eng kèm dự án. Trong bảng gợi ý AI, có thể kiểm tra Ollama trên máy chủ với mô hình mặc định `qwen2.5vl:7b`. Đặt `Ai__LocalModel=off` để tắt. Chế độ trực tuyến vẫn cần bật riêng và xác nhận trước khi gửi ảnh. Chỉ dùng dữ liệu giả lập.

## V12.0 FINAL · Từ xét tuyển đến nhập học

Đọc [hướng dẫn chạy, kịch bản 7 phút và câu hỏi bảo vệ](Docs/V12_FINAL.md). Bản V12.0 giữ giao diện đăng nhập và phần thực nghiệm cũ. Mở **Xét tuyển** để thử các bước sau.

1. **V11.1** — Chạy mô phỏng, lưu từng lần và so sánh chênh lệch theo mã hồ sơ.
2. **V11.2** — Quản trị khóa nguyện vọng, lưu cấu hình, chạy và lưu lần cuối. Duyệt rồi xác nhận công bố. Mỗi đợt chỉ được công bố một lần.
3. **V11.3** — Thí sinh cập nhật kết quả để trả lời. Quản trị xem danh sách dự bị và mời bổ sung chỗ trống.
4. **V11.4** — Thí sinh có lời mời còn hiệu lực tải giấy báo PDF. Quản trị xuất Excel từ danh sách đã công bố.
5. **V11.5** — Kiểm chứng thứ tự xét và hàng dự bị trong các kiểm thử Core (không hiển thị bài học trên giao diện V12.0.3).
6. **V11.6–V11.7** — Kiểm tra quyền và phiên bản trong giao dịch, phân trang kết quả, giảm lần đọc kho khi lưu nguyện vọng. Trình duyệt thử nối lại khi có mạng sau khi hết lượt thử tự động.

Hai bảng mới theo đợt là `selection_runs` và `selection_notices`. Sao lưu cơ sở dữ liệu trước khi nâng cấp. Bắt đầu phiên trống sẽ xóa cả hai bảng dữ liệu này, giữ cấu hình ngành. Tệp JSON phiên làm việc không chứa lịch sử xét hay lời mời.

## V10.8 – V11.0 · Xét tuyển theo nguyện vọng

Dùng dữ liệu giả lập trong cùng một đợt. Các ngưỡng, tên ngành và cách xử lý đồng điểm dưới đây chỉ phục vụ bài tập CTDL&GT.

1. **V10.8 · Quản trị viên** vào **Xếp hạng mẫu → Điền cấu hình mẫu → Lưu cấu hình**. Mẫu mở nguyện vọng, đặt tổng tối thiểu 18, từng môn từ 5 và sàn ngành 18. Tổng xét tuyển lấy điểm trung bình cả năm lớp 10–12 của ba môn tổ hợp đã chọn và cộng ưu tiên mô phỏng. Hệ thống chỉ xét hồ sơ đã kiểm tra và đủ ba điểm. Điểm bằng ngưỡng được chấp nhận.
2. **V10.9 · Thí sinh** đã nộp phiếu vào **Nguyện vọng xét tuyển mẫu**. Nếu vừa mở cấu hình, bấm **Tải lại nguyện vọng**. Chọn lần lượt AT rồi KT và lưu. Mỗi hồ sơ có tối đa ba ngành khác nhau và có thể rút tất cả khi đợt còn mở, chưa khóa. Sau khi sửa phiếu, phải lưu lại để xác nhận. Danh sách này tách khỏi ngành ghi trên phiếu.
3. **V11.0 · Cán bộ hoặc quản trị viên** bấm **Chạy mô phỏng** trong **Xếp hạng mẫu**. Tìm mã hồ sơ để xem thứ tự xét, ngành được xếp và lý do bỏ qua từng nguyện vọng. Thử đặt chỉ tiêu AT bằng 0, lưu và chạy lại. Nếu đủ điểm và KT còn chỗ, hồ sơ chuyển sang NV2. Điểm thấp nhất đã xếp là số liệu của lần chạy đó.

Mỗi đợt có tối đa 20 ngành. Mã và tên được giữ nguyên sau khi lưu. Ngành dừng nhận không chiếm chỗ, các nguyện vọng sau vẫn được xét. Nếu hai tab cùng sửa, tab cũ phải tải lại. Khi cần kết quả ổn định, khóa chỉnh sửa nguyện vọng và hoàn tất thẩm định trước khi chạy. Bảng kết quả là ảnh chụp tại thời điểm chạy, không tự cập nhật, không ghi quyết định trúng tuyển hay thay đổi FIFO. Bảng **Xếp hạng điểm mô phỏng** bên dưới vẫn minh họa top K theo nhóm riêng.

SQLite và SQL Server tự tạo bảng theo đợt. **Bắt đầu phiên trống** xóa nguyện vọng cùng hồ sơ và giữ cấu hình ngành. JSON phiên làm việc không bao gồm cấu hình và nguyện vọng.

### Thuật toán

Bảng băm nối mã hồ sơ với nguyện vọng. Max-Heap lấy tổng điểm giảm dần, cùng điểm thì ưu tiên môn đầu cao hơn rồi mã hồ sơ tăng dần theo thứ tự ký tự. Mỗi hồ sơ chỉ nhận ngành đầu tiên còn chỗ và đạt sàn theo thứ tự người dự tuyển đã chọn. Với n hồ sơ, m danh sách, k hồ sơ đủ điều kiện và g ngành, thời gian trung bình là O(n + m + k log(k+1) + 3kg + g²) tính cả kiểm tra trùng mã ngành. Bộ nhớ O(n + m + g). Nếu nhiều khóa rơi vào cùng một ô của bảng băm, phần tra cứu có thể tăng tới O((n + m)²).

## V10.7

Mở **Thông báo** ngay dưới tên đợt. Hộp này hiển thị 10 cập nhật gần nhất theo giờ Việt Nam. Số mới tính trên 10 dòng đang hiển thị trong phiên đăng nhập. **Đánh dấu đã đọc** áp dụng cho các tab dùng chung phiên và được giữ khi tải lại. Phiên đăng nhập mới có trạng thái đọc riêng.

* **Thí sinh** nhận tin của chính hồ sơ mình khi có kết quả kiểm tra, yêu cầu bổ sung, chuyển trưởng ban, trả thẩm định lại, tiếp nhận yêu cầu xem lại, giữ nguyên kết quả hoặc chuyển phúc tra. Bấm **Xem tiến độ mới** khi đã lưu tệp và đóng phiếu đang nhập. Thông báo kiểm tra hồ sơ không xác nhận trúng tuyển.
* **Cán bộ và quản trị viên** nhận mã phiếu mới, phiếu nộp lại và lượt bổ sung chứng từ trong đợt đã đăng nhập. Tại mục **Thẩm định**, bấm **Cập nhật hàng chờ** khi chưa giữ hồ sơ và không còn thay đổi chưa lưu. Hệ thống không tự nhận hồ sơ.
* **Thử với hai trình duyệt**. Đăng nhập một bên bằng tài khoản cán bộ và một bên bằng phiên thí sinh cùng đợt. Nộp phiếu ở bên thí sinh. Không tải lại bên cán bộ, kiểm tra tin mới rồi đánh dấu đã đọc. Ghi kết quả cần bổ sung ở bên cán bộ. Kiểm tra tin thí sinh, xem tiến độ và nộp bổ sung. Cán bộ sẽ thấy một tin mới cho lần bổ sung đó.

Thông báo dùng kết nối Blazor đang mở trên cùng một tiến trình máy chủ. Sau khi giao dịch thành công, máy chủ báo cho đúng nhóm phiên đọc lại biên nhận hoặc nhật ký thẩm định. Tín hiệu không mang nội dung hồ sơ. Khi mở lại trang, ứng dụng đọc lịch sử từ kho. Không gửi SMS, email hoặc thông báo nền khi đã đóng trang. Không thay đổi lược đồ dữ liệu.

## V10.6

* Cán bộ mở **Hồ sơ có thể trùng** khi đang giữ phiếu. Với JPG và PNG, hệ thống có thể nhận ra ảnh đã thu nhỏ hoặc nén lại. Cảnh báo cho biết loại chứng từ, mã tệp và kích thước ở hai bên. Tệp trùng từng byte vẫn được ưu tiên.
* Chỉ đối chiếu phiên bản hiện hành trong cùng đợt. Kiểm tra chứng từ gốc trước khi kết luận. Các giấy tờ cùng mẫu có thể trông giống nhau. Không tự đổi trạng thái hồ sơ hoặc thứ tự FIFO.
* [Cách thử với ảnh mẫu, thuật toán và giới hạn](Docs/V6_1_DUPLICATES.md). Visual Studio cần khôi phục các gói NuGet SkiaSharp 3.119.4 trong lần dựng đầu tiên. Không cần đặt lại cơ sở dữ liệu.

## V10.5

Quản trị viên mở **Thống kê → Hàng chờ thẩm định → Hoạt động theo cán bộ**, chọn khoảng thời gian rồi bấm **Xuất Excel công việc**. Dữ liệu được đọc lại khi bấm xuất, nên có thể mới hơn bảng tự cập nhật mỗi 15 giây. Chỉ xuất đợt đang đăng nhập. Mỗi lần tạo tệp thành công được ghi vào nhật ký đợt.

* **Tổng hợp** ghi mốc đầu và cuối theo giờ Việt Nam. Một mã phiếu chỉ tính một lần trên toàn đợt trong kỳ, kể cả khi có nhiều cán bộ xử lý.
* **Cán bộ** tính riêng cho từng tài khoản. Nếu A xử lý một phiếu hai lần và B xử lý cùng phiếu một lần, tổng cộng có một hồ sơ, ba lượt hoàn tất và một lượt lặp lại.
* **Chi tiết** liệt kê lượt ghi kết quả theo thứ tự thời gian, phiên bản phiếu và lần ghi của từng cán bộ trên mã đó. Dòng đang giữ nằm cuối bảng, có hạn giữ và không tính vào lượt hoàn tất. Tệp không chứa họ tên thí sinh, số điện thoại, ghi chú, mã giữ hoặc nội dung chứng từ.

Cán bộ thường vẫn chỉ xem phần công việc cá nhân trên web. Báo cáo tiến độ đợt ở nút **Xuất Excel** cũ vẫn hoạt động độc lập.

## V10.3 và V10.4

* Mở bước 1 → **Điền thông tin từ căn cước giả lập** → **Tạo ảnh mẫu** → **Đọc ảnh**. Đây là ảnh văn bản mô phỏng, chỉ dùng dữ liệu giả. Tesseract cục bộ đọc ảnh JPG/PNG tối đa 10 MB. Không dùng giấy tờ thật. Kiểm tra văn bản và bấm **So với phiếu** sau mỗi lần sửa.
* Mã CC-MAU- phải khớp mã trên phiếu nếu đã có. Họ tên, ngày sinh, giới tính và thường trú cần được kiểm tra trước khi bấm **Điền các ô đã chọn**. Ô đã nhập không được chọn sẵn. Thao tác này yêu cầu xác nhận lại cam đoan và OTP trước khi nộp. Hệ thống không xác minh danh tính công dân.
* Mở **Thống kê → Hàng chờ thẩm định**. Quản trị viên chọn **Hoạt động theo cán bộ**, cán bộ chọn **Hoạt động của tôi**. Lọc theo 60 phút, hôm nay hoặc 7 ngày gồm hôm nay. Hai khoảng theo ngày tính từ 0 giờ Việt Nam.
* Trong từng dòng, số lượt lặp lại bằng số lượt ghi kết quả trừ số mã hồ sơ riêng biệt của cán bộ đó trong khoảng đang xem. Cùng hồ sơ có thể được nhiều cán bộ xử lý qua nhiều lần. Số đang giữ và cảnh báo còn tối đa 1 phút tính tại lần cập nhật. Dự báo hàng chờ vẫn dựa trên 60 phút gần nhất. Các số này phản ánh khối lượng, không đo chất lượng thẩm định.

## V10.1 và V10.2

* Ở bước 3 của thí sinh hoặc ô chọn ảnh OCR của cán bộ, chọn JPG/PNG rồi bấm **Căn thẳng và tăng tương phản**. Bản xem trước tạo trên trình duyệt, chỉ đổi đầu vào OCR khi bấm **Dùng bản đã xử lý**. Đổi ảnh sẽ xóa gợi ý và tọa độ cũ. Chọn **Dùng lại ảnh gốc** để quay lại.
* Ảnh chỉ xoay khi có dấu hiệu đủ rõ trong khoảng 3–12° theo một trong hai chiều. Bản đọc có cạnh tối đa 3.200 px, khoảng 6 megapixel và tối đa 10 MB. Luôn đối chiếu lại ảnh gốc trước khi điền. Chứng từ lưu trong kho giữ nguyên.
* [Rà soát trùng hồ sơ](Docs/V6_1_DUPLICATES.md) bổ sung tệp trùng nội dung vào bảng của cán bộ và luồng chuyển quản trị viên. Chỉ đối chiếu trong một đợt trên các phiên bản hiện hành. Dùng cùng tệp chưa đủ để kết luận gian lận.

## V9.9 và V10.0

* Cán bộ có thể kiểm tra ảnh JPG/PNG tại trình duyệt trước khi đọc. Góc nghiêng ước lượng dựa trên độ thẳng hàng của nét tối trong khoảng ±12°. Ảnh ít dòng, chữ viết tay hoặc bảng có nền đậm có thể cho cảnh báo sai. Không đổi ảnh, không tự điền điểm.
* Chọn tệp rỗng hoặc JPG lỗi rồi thử lại với ảnh mẫu. Có thể dừng lượt OCR. Giữ nguyên giới hạn ảnh và kiểm tra ở máy chủ. Xem hướng dẫn chẩn đoán Windows phía trên nếu ứng dụng thoát.
* Phiếu thí sinh có lối tắt tới lỗi ở bước hiện tại, sau đó tới lỗi đầu tiên còn lại. Lưu ý bổ sung không chặn OTP. Thử ngày 2008-02-30 rồi sửa thành 2008-02-29.
* Thẩm định tập trung hiển thị số ô thay đổi, cho phép hoàn tác và hỏi lại khi đóng hoặc nhấn Escape. Đưa vào nháp trước khi đổi tệp. Vẫn phải lưu nháp thẩm định để phục hồi sau tải lại.

## V9.7 và V9.8

* **Thiết bị đăng nhập** trong trang hồ sơ hiển thị các phiên còn hiệu lực của cùng hồ sơ trong cùng đợt trên máy chủ này. Tên thiết bị được suy ra từ trình duyệt. Có thể kết thúc từng phiên hoặc tất cả phiên khác. Nếu đang nhập phiếu, lưu nháp và đóng biểu mẫu trước.
* **Mất cả mật khẩu và mã tra cứu**. Quản trị viên đăng nhập vào đúng đợt, mở Tổng quan → Hỗ trợ khôi phục tài khoản. Sau khi đối chiếu trực tiếp với hồ sơ mẫu, nhập tên đăng nhập, căn cước mẫu đã đăng ký và xác nhận. Trao riêng mã hỗ trợ cho đúng người. Đây là diễn tập xác minh thủ công với dữ liệu mẫu.
* Thí sinh chọn **Quên mật khẩu? → Dùng mã hỗ trợ**. Nhập đúng đợt, tên, mã và mật khẩu mới hai lần. Sau khi thành công, lưu mã tra cứu mới. Mã hỗ trợ không mở được hồ sơ, hết hạn sau 15 phút và bị hủy khi cấp lại hoặc thay mật khẩu thành công.
* Chỉ dùng cho hồ sơ đã có tài khoản. Kho tự tạo bảng candidate_recovery trên SQLite và SQL Server, chỉ lưu dạng băm của mã hỗ trợ. Không đặt lại kho.

## Tài khoản thí sinh V9.5 và V9.6

* **V9.5** Trong hồ sơ, lưu nháp và đóng phiếu đang nhập trước khi chọn **Đổi mật khẩu**. Nhập mật khẩu hiện tại và nhập mật khẩu mới hai lần.
* **V9.6** Ở cổng thí sinh, chọn **Quên mật khẩu?**. Chọn đúng đợt, nhập tên đăng nhập, mã tra cứu bí mật 32 ký tự đang có hiệu lực và mật khẩu mới hai lần. Không dùng mã kích hoạt hoặc mã biên nhận.
* Sau mỗi lần đổi thành công, lưu mã tra cứu mới. Mật khẩu cũ và mã tra cứu cũ hết hiệu lực. Ứng dụng kết thúc các phiên của đúng hồ sơ trên máy chủ đang chạy. Đăng nhập lại bằng mật khẩu mới. Phiếu đã nộp và bản nháp đã lưu được giữ nguyên.
* Hồ sơ chưa có tài khoản vẫn dùng mã tra cứu cũ. Từ V9.8, quản trị viên có thể hỗ trợ khôi phục sau khi đối chiếu thủ công. Không dùng thông tin thật.

## Chạy thử nhanh V12.0

Quản trị viên vào **Tổng quan → Theo dõi đăng ký thí sinh** để xem [cảnh báo theo đợt, cách đọc số lượt và hướng dẫn kiểm thử V9.3](Docs/V9_3_REGISTRATION_WATCH.md).

Mở `TuyenSinh.sln` bằng Visual Studio, chọn `TuyenSinh.Web` làm dự án khởi động và nhấn Ctrl+F5. Truy cập [hướng dẫn theo vai trò](http://localhost:5217/huong-dan.html) trên máy chạy ứng dụng. Để thử đồng thời hai vai trò, dùng cửa sổ thường cho thí sinh và cửa sổ riêng tư cho cán bộ. Dùng hai phiên khác nhau để tránh thay đổi tài khoản của tab đang thao tác.

0. Quản trị viên nhập danh sách mẫu, cấp mã riêng cho từng thí sinh theo [hướng dẫn V9.2](Docs/V9_2_CONTROLLED_ADMISSION.md). Trên cổng thí sinh, chọn **Đăng ký tài khoản**. Chọn đợt, tự đặt tên đăng nhập (4–32 ký tự, không phân biệt hoa thường trong cùng đợt), nhập mật khẩu thử nghiệm (10–128 ký tự) hai lần và mã kích hoạt. Số điện thoại mẫu lấy từ danh sách đã duyệt. Sau khi xác nhận OTP mô phỏng, lưu mã tra cứu dự phòng. Lần sau dùng tên đăng nhập và mật khẩu với đúng đợt. Hồ sơ cũ vẫn mở bằng **Mở hồ sơ bằng mã tra cứu**. SQLite và SQL Server tự tạo bảng candidate_logins khi khởi động. Không cần đặt lại kho.
1. Thí sinh chọn bộ A để xem trường hợp khớp hoặc bộ B để thử bốn mục cần xem lại. Nộp phiếu mẫu rồi đính kèm ảnh mẫu tương ứng.
2. Cán bộ chọn đúng đợt và nhận hồ sơ theo hàng chờ. Mở thẩm định tập trung, đọc chứng từ và kiểm tra gợi ý trước khi ghi kết quả.
3. Thí sinh cập nhật tiến độ. Sửa và xác thực lại nếu khai sai. Nếu nhận thấy cán bộ đọc nhầm, gửi đề nghị xem lại cho đúng lần thẩm định.
4. Cán bộ mở **Bổ sung & tiến độ**, xử lý yêu cầu rồi kiểm tra lịch sử. Quản trị theo dõi hàng chờ và in các phiếu ở **Thống kê**.

Giữ cấu hình SQL Server của nhóm hoặc xem [cách cấu hình SQL Server](Docs/V5_1_RC5_WEB_SQL_SERVER.md). Khi chưa cấu hình, web mặc định mở SQLite riêng. Chỉ thử trên dữ liệu mô phỏng. Không đặt lại kho khi nâng phiên bản.

## Chức năng theo phiên bản

[Đề nghị xem lại, phúc tra và lịch sử sửa phiếu](Docs/V7_5.md)

[In phiếu, lưu PDF và tra cứu bằng QR](Docs/V7_4.md)

[Theo dõi hàng chờ và dự báo](Docs/V7_3.md)

[Tra cứu tên gần đúng](Docs/V7_2.md)

[Bàn đối chiếu tập trung](Docs/V7_1.md)

[Đối chiếu tự động và đánh dấu vị trí trên ảnh](Docs/V7_0.md)

[Nộp nhiều chứng từ và kiểm tra trùng](Docs/V6_9.md)

[Kiểm tra chất lượng và loại chứng từ](Docs/V6_8_DOCUMENTS.md)

[Đọc đồng thời, sao lưu và khôi phục SQL Server](Docs/V6_7_RECOVERY.md)

[Tài khoản riêng và mã xác thực điện thoại](Docs/V6_6_OFFICERS.md)

[Sửa theo yêu cầu, xem lại từng thay đổi](Docs/V6_5_CORRECTIONS.md)

[Nhập điểm cả năm từ ảnh](Docs/V6_4_GRADE_PHOTO.md)

[Biên nhận và khôi phục nháp thẩm định](Docs/V6_3_RECOVERY.md)

[Phân quyền và kiểm tra nhật ký theo đợt](Docs/V6_2_ACCESS.md)

[Cảnh báo hồ sơ có thể trùng](Docs/V6_1_DUPLICATES.md)

[Phân công song song theo FIFO](Docs/V6_0_PARALLEL.md)

[Thống kê và tải báo cáo Excel theo đợt](Docs/V5_9_REPORTS.md)

[Quản lý các đợt tuyển sinh](Docs/V5_8_INTAKES.md)

[Chọn tệp và trang PDF làm căn cứ](Docs/V5_7_BASIS.md)

[Mở V5.6 và kiểm tra chứng từ theo từng lỗi](Docs/V5_6_EVIDENCE.md) · Cán bộ và thí sinh xem đúng loại giấy tờ theo phiên bản và thời điểm thẩm định.

[Chạy V5.5 và đối chiếu hai lần thẩm định](Docs/V5_5_RECHECK.md) · Ghi chú theo mục, so sánh lần trước và lần này cho cả hai vai trò.

[Thí sinh xử lý yêu cầu bổ sung](Docs/V5_4_CORRECTIONS.md) · Đến ô cần sửa hoặc chọn loại giấy tờ từ từng dòng sai lệch.

[Đối chiếu hồ sơ, xem ảnh đã nộp và dùng OCR](Docs/V5_3_REVIEW.md) · Thực hành cán bộ với mẫu A khớp và mẫu B có 4 mục cần xử lý.

[Nhập hai hồ sơ thực hành và đính kèm ảnh](Docs/V5_2_CANDIDATE.md) · Phiếu 5 bước, 30 điểm, bộ A/B và kho ảnh mẫu.

Học viện Kỹ thuật và Công nghệ An ninh — bài tập lớn CTDL&GT, 10 thành viên. Sản phẩm mô phỏng độc lập, không phải cổng chính thức. Không nhập dữ liệu cá nhân thật. Mẫu phiếu, số điện thoại, điểm và diện ưu tiên đều giả lập.

## Bàn giao V5.1
[Hướng dẫn nghiệm thu và bàn giao Final](Docs/V5_1_FINAL_HANDOVER.md) · [Kết quả RC7](Docs/V5_1_RC7_ACCEPTANCE.md) · [Chạy Web SQL Server](Docs/V5_1_RC5_WEB_SQL_SERVER.md). Hai provider SQLite / SQL Server, mặc định SQLite; kiểm thử cả hai trên CI. Không tự chuyển kho thật. Các mục phiên bản bên dưới là lịch sử phát triển.

## Chạy
Visual Studio 2022 + workload ASP.NET and web development + .NET 8 SDK. Mở `TuyenSinh.sln`, chọn `TuyenSinh.Web` làm startup project, F5. Hoặc `dotnet run --project TuyenSinh.Web` (launch profile http://localhost:5217). `NGHIEM_THU.cmd` build Release và chạy MSTest (tối thiểu 280 phép kiểm thử, xem kết quả CI của PR hiện hành).

## V5.1 RC2 — SQLite fixture import và repository đọc
Đọc SQLite fixture riêng qua Mode=ReadOnly, nhập quan hệ và staging archive, đối chiếu BLOB SHA-256, OCR, nháp, lịch sử, test rollback nguyên tử và repository theo scope. Web vẫn SQLite. [Hướng dẫn RC2](Docs/V5_1_RC2_SQLITE_IMPORT.md).

## V5.1 RC1 — SQL Server relational sandbox
Project độc lập `TuyenSinh.SqlSandbox`: EF Core + SQL Server, migration, import fixture từ Core, so sánh điểm/NULL/FIFO/lịch sử và kiểm thử rollback/rowversion. Web tiếp tục SQLite; không tự chuyển dữ liệu. Xem [hướng dẫn SQL Server](Docs/V5_1_SQLSERVER_SANDBOX.md).

## V5.0 — Thiết kế kiến trúc (chờ duyệt)
Ứng dụng chạy vẫn là V4.8 RC1; không đổi code/schema/theme. [Kiến trúc](Docs/V5_0_ARCHITECTURE.md) · [ERD](Docs/V5_0_DATABASE.md) · [Use case và quyền](Docs/V5_0_WORKFLOW.md) · [Migration/test](Docs/V5_0_MIGRATION_ACCEPTANCE.md) · [Quyết định cần duyệt](Docs/V5_0_DECISIONS.md) · [Phân công](Docs/V5_0_TEAM.md). Đã chọn SQL Server + EF Core cho sandbox V5.1; quy chế/hạ tầng pilot vẫn chưa duyệt.

## V4.8 RC1 — Phối hợp thẩm định nhiều cán bộ
Nhận hồ sơ đầu FIFO, giữ tối đa 5 phút mỗi lần (gia hạn thủ công), nhả để chuyển giao, ghi kết quả và nhật ký phân công nguyên tử trong SQLite. Xem [hướng dẫn V4.8](Docs/V4_8_STAFF_WORKFLOW.md). Cần CI xanh và review trước khi merge.

## V4.7 RC1 — Checklist và hướng dẫn sửa phiếu
- Kiểm tra nhiều trường cùng lúc, nhóm theo bốn bước nhập phiếu, chỉ rõ trường và cách sửa; nút Sửa/Xem chuyển bước, đưa tiêu điểm về ô tương ứng nếu có.
- Phân biệt lỗi phải sửa trước bước OTP và lưu ý được bổ sung sau (ví dụ lớp 12 mới có HK I). Chưa kết luận đủ điều kiện hay trúng tuyển. Kiểm tra nghiệp vụ Core và OTP vẫn có hiệu lực.
- Danh sách chứng từ gợi ý theo ưu tiên, chứng chỉ, tình trạng học bạ; dùng chung quy tắc với kho chứng từ sau khi nộp.
- Giữ giao diện V5, các tệp CSS/logo, API, SQLite và thuật toán. Chỉ chỉnh BMI xem trước để không làm lỗi phiên khi nhập số quá lớn hoặc quá nhỏ.
- Xem [phạm vi, kiểm thử và đề xuất phiên bản tiếp theo](Docs/V4_7_CHECKLIST.md).

## V4.6 RC1 — Lưu nháp và khôi phục hồ sơ
- Giữ giao diện V5 của nhóm (logo, màu sắc, sáng/tối); tích hợp cơ chế kết nối lại V4.5.1.
- Bản nháp tự lưu SQLite khi có thay đổi đã truyền tới máy chủ (kiểm tra mỗi 2 giây, lưu khi chuyển bước), khôi phục đúng bước khi tải lại hoặc mở lại bằng mã tra cứu; hết hạn sau 7 ngày kể từ lần lưu cuối.
- Không lưu OTP, mã bí mật hay chứng từ trong nháp; nộp vẫn cần OTP mẫu. Hủy có xác nhận; nộp thành công xóa nháp trong cùng transaction. ETag ngăn tab khác ghi đè.
- Thêm bảng `candidate_drafts` có FK và giới hạn 64 KiB mỗi phiếu. Không thay đổi Core, đường dẫn API, bảng cũ. Chỉ dùng dữ liệu giả lập, vẫn chạy cục bộ.
- Xem [thiết kế, nghiệm thu và đề xuất bản kế tiếp](Docs/V4_6_DRAFTS.md).

## V4.5.1 RC1 — Khôi phục kết nối
- Blazor/SignalR timeout hai phía 60 giây, keep-alive 15 giây, giữ circuit ngắt kết nối tối đa 5 phút (có giới hạn số circuit). Thử kết nối lại tối đa 20 lượt, cách nhau 3 giây chưa kể thời gian kết nối.
- Thông báo tiếng Việt, nút thử lại; không tự reload hoặc nộp lại hồ sơ. Cảnh báo trước khi tải lại vì nháp chưa lưu có thể mất. Phiên xác thực 30 phút giữ nguyên.
- Visual Studio: nếu gặp disconnect khi chạy debug, thử Ctrl+F5 và xem Output (ASP.NET Core Web Server/Debug) vào lúc xảy ra lỗi; không chia sẻ mã bí mật hoặc dữ liệu thật.
- Xem [hướng dẫn chẩn đoán](Docs/V4_5_1_RECONNECT.md). Giữ nguyên Core, API, cơ sở dữ liệu và quyền.

## V4.5 RC1 — Thí sinh không cần tài khoản
- Tại `http://localhost:5217/` hoặc `/candidate`, mở đăng ký trực tiếp. Chọn điện thoại mẫu, nhận mã tra cứu bí mật riêng, lưu mã, tiếp tục phiếu 5 bước và OTP mô phỏng. Quay lại bằng mã tra cứu (không cần tên tài khoản, mật khẩu).
- `/login` chỉ nhận tài khoản cán bộ và quản trị; bàn nghiệp vụ chuyển tới `/staff`. Phiên hồ sơ riêng hết hạn sau 30 phút; mã tra cứu tồn tại trong SQLite cho đến khi reset demo.
- Thêm bảng `candidate_access` (hash SHA-256 của mã ngẫu nhiên 128 bit), không ghi mã rõ vào snapshot/log, không tạo mã cho dữ liệu cũ. Giữ kho SQLite v22, tắt bản cũ trước khi chạy; reset admin xóa cả mã tra cứu. Không mở Internet, không có SMS thật/cấp lại mã mất.
- Xem [thiết kế và giới hạn](Docs/V4_5_ACCOUNTLESS.md). Chưa đủ điều kiện triển khai tuyển sinh thật.  

## V4.4 RC1 — Dễ tiếp cận
- Hướng dẫn theo vai trò ngay tại màn hình đăng nhập, có thể mở trong tab mới từ khu thí sinh/cán bộ mà không rời phiếu đang nhập.
- Cán bộ có lối tắt theo công việc; tên mục chính dễ hiểu. Thí sinh biết việc cần làm với từng trạng thái, tránh nhầm "đã kiểm tra" với "trúng tuyển".
- Giữ nguyên chức năng, event handler, phân quyền, API, SQLite và thuật toán. Không mở kết nối Internet.
- Xem [lộ trình phát triển và tiêu chí nghiệm thu](Docs/ROADMAP.md). RC1 cần CI và kiểm tra tương tác trên desktop/mobile trước khi phát hành.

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
Mở http://localhost:5217 để vào cổng thí sinh (không tài khoản). Cán bộ/quản trị mở http://localhost:5217/login. Hai tài khoản chỉ phục vụ demo:

| Tài khoản | Mật khẩu demo | Vai trò |
|---|---|---|
| canbo | CanBo!Demo22 | Cán bộ tuyển sinh |
| canbo2 | CanBo2!Demo22 | Cán bộ tuyển sinh thứ hai (mẫu) |
| admin | QuanTri!Demo22 | Quản trị viên |

Thí sinh mở trang web và dùng mã tra cứu bí mật để quay lại hồ sơ, nộp phiếu 2026 với OTP mẫu, tải chứng từ, xem tiến độ/lịch sử riêng, sửa phiếu khi cần bổ sung và nộp lại. Cán bộ sử dụng 9 mục nghiệp vụ cũ để thẩm định FIFO/OCR, quản lý hồ sơ, xếp hạng và thống kê. Quản trị viên có thêm xuất toàn bộ JSON và đặt lại kho (xác nhận trước khi xóa). Không sửa phiếu do thí sinh nộp từ cổng cán bộ. Cán bộ có thể tiếp nhận hồ sơ mẫu ngoài miền mã WEB- và hai mã lịch sử dành riêng.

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


### V5.1 RC3 — SQL Server native workflow sandbox

Xem [thiết kế và phạm vi RC3](Docs/V5_1_RC3_SQL_WORKFLOW.md). Luồng ghi thử nghiệm giữ FIFO, lease cán bộ và revision/audit nguyên tử; chưa chuyển Web/SQLite sang SQL Server.


### V5.1 RC4 — Detailed SQL workflow sandbox

Xem [phiếu chi tiết, nháp, OTP, chứng từ và OCR RC4](Docs/V5_1_RC4_DETAILED_SQL.md). Chưa nối Web, không chuyển kho SQLite.


### V5.1 RC5 — SQL Server Web demo

[Hướng dẫn chạy SQL Server với Visual Studio/SSMS](Docs/V5_1_RC5_WEB_SQL_SERVER.md). SQLite mặc định; SQL Server opt-in độc lập, không tự chuyển dữ liệu. Mô hình quan hệ RC4 và Web compatibility store còn riêng.


### V5.1 RC6 — Web SQL relational storage

[Xem thiết kế, nâng cấp RC5 và truy vấn SSMS](Docs/V5_1_RC6_RELATIONAL_WEB.md). Các bảng quan hệ dựng lại Core, JSON đối chứng; SQLite mặc định không thay đổi.


### V5.1 RC7 — Pre-Final acceptance

[Xem nghiệm thu chuyển dữ liệu, benchmark, OCR và backup/restore](Docs/V5_1_RC7_ACCEPTANCE.md). Chỉ thử nghiệm fixture tự sinh và SQL Server local; không cutover kho đang dùng.
