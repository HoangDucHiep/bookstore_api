# Chia việc giữa Claude Code và Antigravity

Mục tiêu: dùng Claude Code (Opus/Sonnet) cho việc **khó và quan trọng**, Antigravity cho việc **dễ, làm theo khuôn có sẵn**, để tiết kiệm token mà không đánh đổi độ đúng ở chỗ quan trọng.

Mỗi GitHub issue có **đúng một** nhãn định tuyến:

| Nhãn | Ai làm | Khi nào |
|---|---|---|
| `agent:claude` | Claude Code | Việc cần thiết kế, hoặc sai thì mất tiền, mất hàng, lộ dữ liệu |
| `agent:antigravity` | Antigravity | Việc lặp lại một khuôn đã có trong code, sai thì dễ thấy và dễ sửa |

## Bắt buộc Claude Code

Một ticket thuộc về Claude nếu nó làm **bất kỳ** điều nào dưới đây:

- Thiết kế: lên plan, grilling, tách ticket, đặt khuôn đầu tiên cho một loại feature, đổi kiến trúc hoặc cách xử lý lỗi.
- Tiền và tồn kho: checkout, trừ kho, coupon (tính giảm, `UsedCount`, hoàn lượt), tính tổng tiền.
- Thanh toán: mọi thứ liên quan VNPay (ký, IPN, ReturnUrl, `TxnRef`), chuyển `PaymentStatus`.
- Bảo mật: đăng ký, đăng nhập, token, mật khẩu, phân quyền theo chủ sở hữu, kiểm tra upload file.
- Trạng thái đơn: state machine, hủy đơn, job hết hạn.
- Dữ liệu: migration đổi schema lớn, query cần transaction hoặc concurrency.
- Sửa bug mà nguyên nhân chưa rõ sau 2 lần thử.

## Phù hợp Antigravity

- CRUD theo khuôn đã có (vd thêm entity giống Category).
- DTO, validator, `[ProducesResponseType]`, XML summary cho Swagger.
- Endpoint đọc/lọc/phân trang theo khuôn đã có.
- Provider thay thế sau một interface đã định nghĩa (vd Cloudflare R2 sau `IFileStorage`, Resend sau `IEmailSender`).
- Cấu hình: CI, Dockerfile, docker-compose, rate limit, CORS, headers.
- Seed data, README, sơ đồ mermaid, email template.

## Khi Antigravity phải dừng và trả việc

Antigravity **không** tự quyết mà gỡ `agent:antigravity`, gắn `agent:claude`, và comment lý do lên issue khi:

- Việc chạm vào một mục trong "Bắt buộc Claude Code".
- Ticket mơ hồ hoặc mâu thuẫn với `PRD.md`, `AGENTS.md`, `GLOSSARY.md`, ADR.
- Build hoặc test vẫn đỏ sau 2 lần sửa.
- Cần thêm thư viện hoặc đổi interface dùng chung.

## Review

- Chủ repo đọc **mọi** PR (để hiểu từng dòng code).
- Claude Code chạy `/code-review` thêm cho PR chạm tiền, tồn kho, auth, hoặc schema DB, kể cả khi PR đó do Antigravity làm.
