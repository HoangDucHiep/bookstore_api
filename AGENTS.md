# AGENTS.md: Hướng dẫn cho Coding Agent (BookStore API)

Bạn là coding agent làm việc trong repo **BookStore API** (ASP.NET Core (.NET 10)). Yêu cầu sản phẩm đầy đủ nằm ở `PRD.md`. **Luôn đọc `PRD.md` trước khi bắt đầu một milestone.** Nếu AGENTS.md và PRD.md mâu thuẫn, hỏi lại người dùng, không tự quyết.

File này được **cả Claude Code và Antigravity** đọc. Thuật ngữ nghiệp vụ nằm ở `GLOSSARY.md`, quyết định kiến trúc ở `docs/adr/`. Cách chia việc giữa hai công cụ nằm ở `docs/agents/routing.md`.

**Tài liệu này chỉ mô tả logic và quy tắc, không chứa code mẫu.** Hãy tự thiết kế cách cài đặt phù hợp với phiên bản thư viện đang dùng, tra tài liệu chính thức khi cần, và không giả định rằng cách viết quen thuộc từ phiên bản cũ vẫn đúng.

Chủ repo là sinh viên làm portfolio cho vị trí intern backend, có deadline 5 ngày và **phải hiểu mọi dòng code** để trả lời phỏng vấn. Vì vậy:

- Ưu tiên code **đơn giản, dễ đọc, dễ giải thích** hơn code "thông minh".
- Sau mỗi milestone, tóm tắt ngắn: đã làm gì, quyết định thiết kế quan trọng và lý do, cách chạy/test.
- Không thêm thư viện, pattern, tính năng ngoài PRD khi chưa hỏi.

---

## 1. Tech stack (cố định)

## .NET 10, ASP.NET Core Web API (Controllers), EF Core 10 + Npgsql (PostgreSQL), FluentValidation, Serilog, JWT + refresh token, MailKit (SMTP dev) + Resend HTTP API (prod), Cloudflare R2 + Local storage, SixLabors.ImageSharp, Swashbuckle, xUnit + NSubstitute + FluentAssertions + Testcontainers.

## 2. Cấu trúc solution

```
backend/
  BookStore.slnx, Directory.Build.props, global.json, Dockerfile
  src/
    BookStore.Domain/          # Entities, Enums, DomainException. KHÔNG phụ thuộc project nào
    BookStore.Application/     # Services theo feature, DTOs, Validators, Interfaces (IAppDbContext, IEmailSender, IFileStorage, IVnPayService, IClock, ICurrentUser)
    BookStore.Infrastructure/  # AppDbContext, Configurations, Migrations, VNPay, Email, Storage, BackgroundServices, Auth (JWT)
    BookStore.Api/             # Controllers, Middleware, Program.cs, Swagger, DI extensions
  tests/
    BookStore.UnitTests/
    BookStore.IntegrationTests/
frontend/                      # Next.js (storefront + admin), gọi API qua proxy /api
docs/, docker-compose*.yml, Caddyfile, scripts/, .github/   # ở gốc repo
```

Quy tắc phụ thuộc: `Api → Application + Infrastructure`, `Infrastructure → Application`, `Application → Domain`. Vi phạm = lỗi.

Trong `Application` và `Api` tổ chức **theo feature** (Auth, Books, Cart, Orders, Payments, Reviews...) thay vì theo loại kỹ thuật.

---

Frontend (`frontend/`): Next.js App Router + TypeScript + Tailwind. Gọi API qua proxy `/api` (ADR 0004). Chạy `npm run lint` và `npm run build` trong `frontend/` sau mỗi thay đổi đáng kể. Next.js ở đây là bản mới có thay đổi so với kiến thức cũ: đọc `frontend/node_modules/next/dist/docs/` trước khi dùng API chưa chắc chắn.

## 3. Lệnh thường dùng

```bash
docker compose up -d db mailpit                         # DB + mail dev
dotnet build backend/BookStore.slnx
dotnet test backend/BookStore.slnx
dotnet run --project backend/src/BookStore.Api
dotnet ef migrations add <Name> -p backend/src/BookStore.Infrastructure -s backend/src/BookStore.Api
dotnet ef database update -p backend/src/BookStore.Infrastructure -s backend/src/BookStore.Api
dotnet format
```

Mailpit UI: http://localhost:8025. Swagger: `/swagger`.

Chạy `dotnet build` và `dotnet test` **sau mỗi thay đổi đáng kể** và sửa lỗi trước khi sang việc khác. Không báo "xong" khi build hoặc test đang đỏ.

---

## 4. Quy ước code

**Chung**

- C# 14 (mặc định của .NET 10), `nullable` bật, `ImplicitUsings` bật, file-scoped namespace.
- Async đầy đủ, mọi method I/O nhận `CancellationToken` và truyền xuống EF Core.
- Tên: `PascalCase` cho type/method/property, `_camelCase` cho private field, hậu tố `Async` cho method async.
- Một class một file. Method ngắn, tên rõ nghĩa; comment chỉ để giải thích **vì sao**, không giải thích **cái gì**.
- Không để `TODO` mơ hồ; nếu để lại thì ghi rõ lý do.

**Domain**

- Entity có private setter, thay đổi trạng thái qua method nghiệp vụ (vd `order.MarkPaid(...)`, `order.Cancel(reason)`), ném `DomainException` khi vi phạm quy tắc (vd chuyển trạng thái sai).
- Enum lưu dạng string trong DB.

**Application**

- Controller **mỏng**: nhận request, gọi service, trả kết quả. Không chứa logic nghiệp vụ, không truy cập DbContext.
- Service trả `Result<T>` hoặc ném exception nghiệp vụ có kiểu (`NotFoundException`, `ValidationException`, `ConflictException`, `ForbiddenException`, `BusinessRuleException`); middleware map sang ProblemDetails. Chọn **một** cách và dùng nhất quán toàn dự án.
- DTO riêng cho request/response (dùng `record`). **Không bao giờ trả entity ra ngoài API.**
- Validator FluentValidation cho mọi request DTO; tự động validate qua filter/middleware.

**Infrastructure / EF Core**

- Cấu hình entity bằng `IEntityTypeConfiguration<T>`, không dùng data annotation trong Domain.
- Index cho: `Email`, `Slug`, `OrderNumber`, `TxnRef`, FK, cột lọc thường dùng.
- Tiền tệ: `decimal` với `HasPrecision(18, 0)`.
- Query đọc dùng `AsNoTracking` và projection (`Select` sang DTO). Tránh N+1.
- Mọi list endpoint **bắt buộc phân trang** (`page`, `pageSize` mặc định 20, tối đa 100) trả `PagedResult<T>`.
- Thời gian dùng `IClock` (để test được), lưu UTC.

**API**

- Route: `/api/v1/...`, REST, danh từ số nhiều, HTTP status đúng nghĩa (201 + Location khi tạo, 204 khi xóa, 400/401/403/404/409/422).
- Lỗi trả **ProblemDetails**, có `traceId`. Không lộ stack trace hay thông tin nội bộ ở production.
- Mỗi endpoint có `[ProducesResponseType]` và XML summary ngắn để Swagger đọc được.
- Phân quyền bằng `[Authorize]` / `[Authorize(Roles = "Admin")]`. Kiểm tra quyền sở hữu resource trong service (user chỉ thao tác dữ liệu của chính mình; resource của người khác trả **404**).

---

## 5. Quy tắc nghiệp vụ quan trọng (không được làm sai)

### 5.1 Tồn kho và checkout

- Checkout nằm trong **một transaction**.
- Trừ kho phải **nguyên tử và có điều kiện**: một thao tác cập nhật duy nhất chỉ thành công khi sách còn bán, chưa bị xóa và tồn kho còn đủ số lượng cần mua. Tuyệt đối không đọc tồn kho lên rồi mới kiểm tra và ghi lại. Nếu thao tác không ảnh hưởng dòng nào thì coi là hết hàng và hủy cả giao dịch checkout bằng lỗi xung đột.
- Khi hủy/hết hạn đơn: hoàn kho và hoàn lượt coupon trong transaction.
- Luôn dùng **giá hiện tại từ DB** khi checkout, không tin giá từ client. `OrderItem` lưu snapshot giá và tên sách.
- Tính tiền ở server: `Subtotal → Discount → ShippingFee → Total`.

### 5.2 Coupon

- Mã luôn chuẩn hóa uppercase, trim.
- Tăng `UsedCount` theo kiểu nguyên tử và có điều kiện: chỉ tăng khi coupon không giới hạn lượt hoặc số lượt đã dùng còn nhỏ hơn giới hạn. Nếu không có dòng nào được cập nhật thì coi là hết lượt. Không đọc rồi ghi.
- Kiểm tra `PerUserLimit` bằng `CouponUsage`.
- Giảm giá không âm, không vượt subtotal, áp `MaxDiscountAmount` cho loại phần trăm.

### 5.3 VNPay (khu vực dễ sai nhất, làm cẩn thận)

- Tham số `vnp_*` **sắp xếp tăng dần theo tên** (ordinal) trước khi ký.
- Chữ ký: **HMAC SHA512** với `HashSecret`, trên chuỗi query đã URL-encode theo đúng chuẩn trong tài liệu VNPay. Bỏ `vnp_SecureHash` (và `vnp_SecureHashType` nếu có) khi verify.
- `vnp_Amount` = số tiền VND **× 100**. Khi verify IPN phải chia 100 rồi so sánh với `Order.Total`.
- `vnp_TxnRef` phải duy nhất mỗi lần tạo thanh toán (không dùng OrderId trần). Lưu vào `PaymentTransaction.TxnRef`.
- `vnp_CreateDate`/`vnp_ExpireDate` định dạng `yyyyMMddHHmmss` theo **giờ Việt Nam (UTC+7)**.
- `vnp_IpAddr` lấy từ request (xử lý được `X-Forwarded-For` khi chạy sau proxy).
- **ReturnUrl chỉ để hiển thị.** Chỉ **IPN** được đổi trạng thái đơn/thanh toán.
- Thứ tự xử lý IPN: verify chữ ký → tìm giao dịch/đơn → so số tiền → kiểm tra đã xử lý chưa (idempotent) → cập nhật trong transaction → trả phản hồi đúng định dạng và đúng bộ mã `RspCode`/`Message` mà VNPay quy định cho từng tình huống (thành công, sai chữ ký, không thấy đơn, sai số tiền, đã xác nhận trước đó, lỗi khác). **Không tự đoán mã và định dạng, phải đối chiếu tài liệu chính thức của VNPay.**
- Luôn lưu `RawData` của callback. Không log `HashSecret` hay chữ ký đầy đủ.
- Viết `VnPayLibrary` tách riêng, có **unit test** cho: tạo URL, verify chữ ký đúng/sai, sai số tiền, IPN lặp.
- Tài liệu chính thức là nguồn đúng nhất. Nếu không chắc về tham số hoặc mã lỗi, **hỏi người dùng hoặc tra tài liệu**, không đoán.

### 5.4 Auth

- Access token 15 phút, refresh token 7 ngày, **lưu hash (SHA-256) trong DB**, không lưu plain.
- Refresh có **rotation**; phát hiện dùng lại token cũ đã bị thay thì thu hồi toàn bộ token của user.
- Token xác nhận email/đặt lại mật khẩu: random an toàn, lưu hash, có hạn, dùng một lần.
- Thông báo lỗi đăng nhập chung chung (không tiết lộ email có tồn tại).
- Quên mật khẩu luôn trả cùng một thông điệp dù email có tồn tại hay không.

### 5.5 Upload ảnh

- Kiểm tra **chữ ký nhị phân đầu file (magic bytes)** của JPEG, PNG, WebP thay vì tin phần mở rộng hoặc Content-Type, giới hạn 5 MB, chỉ jpg/png/webp.
- Đặt lại tên file bằng GUID, không dùng tên người dùng gửi.
- Decode bằng ImageSharp (nếu decode lỗi thì từ chối), resize cạnh dài tối đa 1200px, tạo thumbnail 300px, lưu webp.
- Mọi thao tác qua `IFileStorage`; không gọi R2/disk trực tiếp từ service nghiệp vụ.
- Xóa record ảnh thì xóa cả file trên storage (best-effort, log lỗi nếu thất bại).

### 5.6 Email (Outbox)

- Service nghiệp vụ **không gửi email trực tiếp**; chỉ ghi `EmailOutbox` trong cùng transaction.
- `BackgroundService` đọc outbox `Pending`, gửi, đánh dấu `Sent`; lỗi thì tăng `RetryCount`, backoff, tối đa 5 lần rồi `Failed`.
- Template HTML đặt trong `Infrastructure/Email/Templates`, HTML-encode mọi dữ liệu người dùng chèn vào.

### 5.7 Review

- Chỉ cho review khi user có đơn `Completed` chứa sách đó; một review/sách/user.
- Cập nhật `AverageRating`, `ReviewCount` của Book trong **cùng transaction** với thao tác review (tính lại bằng aggregate, không cộng dồn thủ công).

### 5.8 Background jobs

- Job hủy đơn hết hạn chạy mỗi phút, xử lý theo lô, mỗi đơn một transaction riêng.
- Job phải bắt exception, log, và **không bao giờ làm sập app**. Dùng `IServiceScopeFactory` để tạo scope (DbContext là scoped).
- Job phải **idempotent** (chạy lặp hoặc chạy sau restart không gây sai dữ liệu).

---

## 6. Bảo mật (bắt buộc)

- **Không commit secret.** Dùng User Secrets (dev) và biến môi trường (prod). Có `.env.example` chứa tên biến, không chứa giá trị thật. `.gitignore` phải chặn `.env`, `appsettings.*.local.json`, `*.pfx`.
- Không log mật khẩu, token, `HashSecret`, API key, dữ liệu thanh toán nhạy cảm.
- Dùng DTO riêng cho input để chặn mass assignment (không bind trực tiếp entity).
- Rate limiting: `auth/*` chặt (vd 5 req/phút/IP), phần còn lại nới hơn.
- CORS theo môi trường; production chỉ cho phép origin cấu hình.
- Bật HTTPS redirection, HSTS ở production; thêm security headers cơ bản.
- Parameterized query (EF Core mặc định); nếu viết raw SQL thì chỉ dùng `FromSql`/`ExecuteSql` có tham số.
- Nếu phát hiện bạn lỡ để secret vào file sẽ commit, **dừng lại và báo ngay**.

---

## 7. Testing

- **Unit test** (bắt buộc): `VnPayLibrary`, tính giá/coupon, state machine của Order, validator quan trọng, logic review rating.
- **Integration test** (Testcontainers + WebApplicationFactory), tối thiểu các luồng:
    1. Đăng ký → xác nhận → đăng nhập → refresh token.
    2. Giỏ hàng → checkout → kiểm tra tồn kho giảm, đơn `Pending`.
    3. **Mua song song** khi `Stock = 1`: chỉ một request thành công, kho không âm.
    4. **IPN lặp** cùng giao dịch: chỉ xử lý một lần.
    5. Hủy đơn / đơn hết hạn: hoàn kho và coupon.
    6. Phân quyền: user A không xem/hủy được đơn của user B.
- Đặt tên test: `Method_Scenario_ExpectedResult`. Test độc lập, không phụ thuộc thứ tự.
- Không viết test chỉ để tăng coverage; test phải kiểm chứng hành vi quan trọng.

---

## 8. Quy trình làm việc (workflow)

Làm theo **milestone nhỏ**, theo kế hoạch 5 ngày trong `PRD.md` mục 9. Với mỗi milestone:

1. Đọc phần liên quan trong `PRD.md`. Nếu mơ hồ, **hỏi một câu ngắn** trước khi code.
2. Lên kế hoạch ngắn (danh sách file sẽ tạo/sửa). Với việc lớn (migration lớn, thay đổi kiến trúc) chờ người dùng đồng ý.
3. Code theo lát cắt dọc (entity → config → service → controller → validator → test) cho **từng feature một**, không làm dàn trải nửa vời.
4. `dotnet build` + `dotnet test`, sửa đến khi xanh.
5. Cập nhật Swagger/README nếu có thay đổi API.
6. Commit nhỏ, rõ nghĩa theo **Conventional Commits**: `feat(orders): add atomic stock deduction`, `fix(vnpay): sort params ordinally`, `test(...)`, `chore(...)`, `docs(...)`. Làm trên nhánh feature, merge vào `main` khi build/test xanh.
7. Báo cáo tóm tắt cho người dùng: đã xong gì, quyết định đáng chú ý, việc còn lại, rủi ro.

**Thứ tự ưu tiên**: P0 → P1 → P2 (theo `PRD.md`). Không làm P2 khi P0/P1 chưa xong và chưa deploy được. `main` luôn phải build và chạy được.

**Migrations**: mỗi migration một thay đổi logic, đặt tên rõ nghĩa. Không sửa migration đã áp dụng; tạo migration mới. Seed data (admin, danh mục, sách demo, coupon) qua một seeder idempotent chạy khi khởi động (chỉ ở môi trường cho phép).

---

## 9. Những điều KHÔNG được làm

- Không tự ý thêm tính năng, thư viện, hoặc đổi stack ngoài PRD.
- Không trả entity trực tiếp ra API; không để controller truy cập DbContext.
- Không đọc-rồi-ghi cho tồn kho/coupon (phải nguyên tử).
- Không đổi trạng thái đơn ở ReturnUrl VNPay.
- Không tin giá, tổng tiền, hay trạng thái do client gửi.
- Không bỏ qua `CancellationToken`, không dùng `.Result`/`.Wait()`/`async void`.
- Không nuốt exception (`catch {}` rỗng).
- Không commit secret, file `.env`, thư mục `bin/obj`, file upload local.
- Không xóa hoặc vô hiệu hóa test để làm xanh build.
- Không dùng `git push --force`, không sửa lịch sử `main`.
- Không giả vờ đã chạy/kiểm thử: nếu không chạy được thì nói rõ.

---

## 10. Khi nào phải dừng lại và hỏi

- Yêu cầu trong PRD mơ hồ hoặc mâu thuẫn.
- Cần quyết định ảnh hưởng nhiều module (đổi schema lớn, đổi cách xử lý lỗi).
- Cần tài khoản/khóa bên thứ ba (VNPay, Resend, Cloudflare R2, Neon) mà chưa có trong cấu hình.
- Test thất bại mà bạn không chắc nguyên nhân sau 2 lần thử sửa.
- Sắp trễ lịch so với kế hoạch: báo rõ phần nào đề xuất cắt.

---

## 11. Deploy & tài liệu (Ngày 5)

- `Dockerfile` multi-stage (sdk build → aspnet runtime), chạy non-root, đọc port từ biến môi trường, `HEALTHCHECK`.
- `docker-compose.yml`: `api`, `db` (postgres), `mailpit`. Chạy được bằng `docker compose up`.
- GitHub Actions: restore → build → test (Testcontainers cần Docker, runner `ubuntu-latest` đã có) trên mỗi push/PR.
- Tự động chạy migration khi khởi động ở môi trường demo (hoặc bước migrate riêng, ghi rõ trong README).
- Production: `Email__Provider=Resend`, `Storage__Provider=R2` (free tier thường chặn SMTP và xóa file local).
- `README.md` phải có: giới thiệu, tính năng, tech stack, kiến trúc, **ERD (mermaid)**, **sơ đồ luồng thanh toán VNPay (mermaid sequence)**, hướng dẫn chạy local và Docker, bảng biến môi trường, tài khoản demo, link live Swagger, cách chạy test, hạn chế đã biết và hướng phát triển.

---

## 12. Định nghĩa "xong" cho một task

Một task chỉ được coi là xong khi: code build sạch, không warning mới đáng kể, test liên quan pass, endpoint xuất hiện đúng trong Swagger, validate input đầy đủ, lỗi trả đúng ProblemDetails, không vi phạm mục 5, 6, 9, và bạn đã tóm tắt thay đổi cho người dùng.

---

## Agent skills

### Issue tracker

Issue nằm trên GitHub Issues của `HoangDucHiep/bookstore_api`, thao tác bằng `gh`. See `docs/agents/issue-tracker.md`.

### Triage labels

Dùng 5 nhãn mặc định (`needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`). See `docs/agents/triage-labels.md`.

### Routing labels

Mỗi ticket có đúng một nhãn `agent:claude` (việc khó, Claude Code) hoặc `agent:antigravity` (việc dễ, Antigravity). See `docs/agents/routing.md`.

### Domain docs

Single-context: một `GLOSSARY.md` và `docs/adr/` ở gốc repo. See `docs/agents/domain.md`.

"Commit message chỉ mô tả thay đổi. Không thêm trailer, chữ ký, Co-Authored-By, Claude-Session hay bất kỳ nhắc đến Claude hoặc AI."
