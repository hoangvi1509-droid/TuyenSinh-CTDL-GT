# V5.0 — Use case, quy trình và ma trận quyền

**Thiết kế đề xuất**, chưa thay đổi mã V4.8. Phân biệt quyền đang chạy (demo staff/admin nhìn toàn kho) với chính sách theo đợt/tài nguyên cần triển khai, kiểm thử và được duyệt trước pilot. Không tự nhận đây là quy định tuyển sinh của Học viện.

## 1. Use case có điều kiện và kết quả

| ID | Tác nhân, mục tiêu | Điều kiện và luồng chính | Kết quả / ngoại lệ |
|---|---|---|---|
| UC01 | Thí sinh mở hồ sơ | Đợt cho phép nhận; tạo shell, cấp grant và mã bí mật một lần | current_revision=NULL; không vào FIFO; nếu rate limit/đợt đóng từ chối, không tạo shell |
| UC02 | Thí sinh mở lại | Mã bí mật ⇒ digest ⇒ grant còn hiệu lực ⇒ phiên theo hồ sơ | Sai/hết hạn trả lỗi chung, không lộ hồ sơ; grant bị revoke phiên hết quyền |
| UC03 | Thí sinh lưu nháp | Đúng grant, tag và base revision; 5 bước, giới hạn payload | Cập nhật ETag/TTL (demo V4.6: 7 ngày), nháp không phải phiếu; stale yêu cầu nạp lại |
| UC04 | Thí sinh nộp phiếu | Kiểm tra form/đợt, challenge đã verify đúng draft digest/số điện thoại; khóa tài nguyên và hàng điều phối khi commit | Phiếu bất biến revision 1 hoặc revision+1, enqueue, consume OTP, xóa draft, audit; rollback toàn bộ nếu thất bại |
| UC05 | Thí sinh/cán bộ được phép tải chứng từ | Đúng scope, giới hạn tệp, quarantine và scan; version hóa | Chỉ metadata ready được đưa vào evidence set; nếu sau submit/tập đang giữ phải đi theo bổ sung hoặc policy chứng từ đã duyệt |
| UC06 | Cán bộ nhận hồ sơ | Có role đúng đợt; lấy head FIFO chưa hoàn tất; session/token riêng tab; giữ 5 phút mẫu | Có holder/expiry; người khác chỉ thấy trạng thái phù hợp scope; head đang giữ trả conflict, không nhảy hàng |
| UC07 | Gia hạn/nhả/chuyển giao | Chung scope, đúng holder + phiên/tab và còn hạn | Gia hạn thêm 5 phút mẫu hoặc nhả, audit; không đổi sequence; hết hạn cho nhận lại chính head |
| UC08 | Cán bộ đối chiếu | Holder có lease; OCR chỉ cung cấp gợi ý, xác minh nguồn/trang, đối chiếu theo phiên bản | Lưu kết quả so sánh; chưa rõ/thiếu không tự match; chỉ review completion đổi trạng thái |
| UC09 | Cán bộ hoàn tất | Khóa + kiểm tra phiên/lease/row version/revision/evidence set; ghi outcome | Verified hoặc NeedsCorrection, lưu round/item/audit/nhả cùng commit; stale hoặc sai scope không ghi |
| UC10 | Thí sinh bổ sung | NeedsCorrection, sửa khai báo nếu có OTP hoặc nộp evidence set mới | Sửa phiếu tăng revision; bổ sung chứng từ giữ revision, tạo set mới; enqueue cuối FIFO, giữ lịch sử |
| UC11 | Thí sinh xem tiến độ | Phiên đúng grant | Trả trạng thái, kết quả/yêu cầu bổ sung đã công bố của chính mình; không trả nhật ký nội bộ |
| UC12 | Quản trị cấu hình đợt | Scope quản trị, rule version được duyệt | Tạo/cấu hình đợt, danh mục, phân quyền; không mặc định có quyền đọc hồ sơ |
| UC13 | Người phê duyệt (tùy chọn) | Quy trình phê duyệt được nhà trường duyệt; đúng scope, yêu cầu cấp 2 | Ghi decision riêng, không sửa review lịch sử, không tự trúng tuyển. Tắt module khi chưa duyệt |
| UC14 | Kiểm tra viên | Quyền đọc audit thuộc scope | Xem metadata tối thiểu, không sửa hồ sơ hoặc audit |
| UC15 | Cấp lại / thu hồi mã | Hỗ trợ xác minh chủ thể theo quy trình được duyệt | Tắt cấp lại cho đến khi có quy trình; không hỏi public code/phone rồi cấp quyền; revoke grant/phiên cũ khi rotate |

## 2. Luồng tuần tự nộp và bổ sung

```mermaid
sequenceDiagram
  actor T as Thí sinh
  participant W as Candidate service
  participant O as OTP adapter
  participant DB as CSDL quan hệ
  T->>W: Mở hồ sơ qua grant
  W->>DB: Kiểm tra scope
  T->>W: Lưu nháp tag hiện tại
  W->>DB: Kiểm tra base revision và lưu ETag mới
  T->>W: Yêu cầu xác thực
  W->>O: Tạo challenge gắn digest
  O-->>T: Kênh gửi được duyệt (demo khác)
  T->>W: Xác thực và nộp đúng nháp
  W->>DB: Transaction: consume OTP + version + enqueue + erase draft + audit
  alt Thành công
    DB-->>W: Commit
    W-->>T: Đã nộp, trạng thái Pending
  else Stale hoặc lỗi
    DB-->>W: Rollback
    W-->>T: Nạp lại hoặc xác thực lại
  end
```

```mermaid
sequenceDiagram
  actor A as Cán bộ A
  actor B as Cán bộ B
  participant S as Review service
  participant DB as CSDL
  A->>S: Claim đầu FIFO
  S->>DB: Lock queue_control và head; cấp lease
  B->>S: Claim cùng đợt
  S-->>B: Conflict; không bỏ qua head
  A->>S: Complete với lease/revision/set
  S->>DB: Kết quả, audit, đóng queue và session
  DB-->>S: Commit
  B->>S: Claim head tiếp theo
```

Nếu A nhả/hết hạn trước complete, B nhận **cùng head**, token A mất hiệu lực; ghi trễ từ A bị từ chối. Nếu hồ sơ cần bổ sung, thí sinh nộp lại vào cuối FIFO theo UC10.

## 3. Ma trận quyền theo tài nguyên

Ký hiệu: ✓ = có điều kiện scope; H = chỉ khi đang giữ đúng hồ sơ; Đ = chỉ khi chính sách/quy trình được duyệt và cấp quyền; — = từ chối mặc định. Admin không mặc định kế thừa staff/approval; kiêm nhiệm phải được cấp role riêng. Cột audit chỉ đọc projection theo scope. OCR worker là danh tính dịch vụ, không phải người dùng.

| Tác vụ | Thí sinh (chính mình) | Cán bộ (đợt được giao) | Phê duyệt | Quản trị | OCR worker | Kiểm tra viên |
|---|---|---|---|---|---|---|
| Tạo/lưu nháp | ✓ | — | — | — | — | — |
| OTP/nộp/sửa theo yêu cầu | ✓ | — | — | — | — | — |
| Đọc phiếu/thông tin khai báo | ✓ | H | Đ | — | — | — |
| Danh sách chờ metadata tối thiểu | — | ✓ | Đ | Đ | — | — |
| Tải chứng từ | ✓ | H | — | — | — | — |
| Đọc chứng từ | ✓ | H | Đ | — | ✓ theo job | — |
| Claim/renew/release | — | ✓/H/H | — | — | — | — |
| Yêu cầu OCR | — | H | — | — | — | — |
| Ghi gợi ý OCR | — | — | — | — | ✓ theo job | — |
| Ghi kết quả thẩm định | — | H | — | — | — | — |
| Bổ sung theo yêu cầu | ✓ | — | — | — | — | — |
| Xem tiến độ đã công bố | ✓ | ✓ | Đ | Đ (tổng hợp) | — | — |
| Phê duyệt cấp 2 | — | — | Đ | — | — | — |
| Lưu trữ hồ sơ | — | Đ | Đ | — | — | — |
| Quản lý đợt/danh mục | — | — | — | ✓ | — | — |
| Cấp/thu hồi quyền | — | — | — | ✓ | — | — |
| Cấp lại mã | — | — | — | Đ (quy trình hỗ trợ riêng) | — | — |
| Xem audit nội bộ | — | ✓ thao tác của mình | Đ | Đ | — | ✓ |
| Sửa/xóa audit trực tiếp | — | — | — | — | — | — |
| Reset demo | — | — | — | ✓ chỉ sandbox | — | — |

Điều kiện bổ sung: grant chưa revoke, scope đợt chưa revoke, trạng thái đúng, lease còn hạn nếu H, quyền kiểm tra **mỗi lần server thực thi**; không tin client truyền owner/role. Phân quyền staff theo head/hold là đề xuất chặt hơn demo V4.8: cần UAT với cán bộ trước khi áp dụng. Quyền archive/chỉnh hộ trong demo không được tự đưa vào production.

## 4. Nhiều đợt tuyển sinh — mô hình đề xuất

- Mỗi đợt có mã, thời gian, rule version, danh mục tuyển, scope cán bộ và FIFO riêng. Mã hồ sơ công khai duy nhất trong đợt; ID nội bộ toàn hệ thống. Không tự động gộp hai thí sinh từ trùng số điện thoại.
- DRAFT → OPEN → CLOSED → ARCHIVED là vòng đời dự kiến **của đợt**, không phải FileStatus. DRAFT cấu hình, OPEN cho start/submit theo mốc; CLOSED không nhận hồ sơ mới, bổ sung/hoàn tất còn tồn chỉ khi policy cho phép; ARCHIVED đọc theo quyền. Mốc múi giờ hiển thị do đơn vị xác nhận, dữ liệu lưu UTC.
- Rule version đã dùng không chỉnh tại chỗ; thay đổi quy định tạo version mới, tác động đến hồ sơ cũ phải có quyết định riêng. Dữ liệu xếp hạng V4.8 chỉ là ví dụ học tập, không dùng chỉ tiêu/điểm mẫu làm điều kiện thực.
- Hàng đợi của mỗi đợt strict FIFO; không tự chuyển sang ưu tiên Max-Heap. Song song giữa hai đợt là mục tiêu thiết kế, cần kiểm thử và duyệt.
- Phê duyệt 2 cấp nếu nhà trường yêu cầu: cán bộ ghi kết quả đối chiếu → người phê duyệt xem đúng snapshot → approve/return với lý do, lưu lịch sử độc lập. Không thay hoặc xóa kết quả cũ; không quyết định trúng tuyển từ Verified. Khi chưa duyệt, không triển khai quyền này.

## 5. Các tiêu chí bảo toàn

Bất kỳ transition không có use case/policy đều từ chối. Không biến trạng thái Held thành FileStatus mới ở V5.1 nếu chưa chốt. Kiểm tra cụ thể xem [migration và acceptance](V5_0_MIGRATION_ACCEPTANCE.md).
