# BookStore API

RESTful backend API cho cửa hàng sách trực tuyến, xây dựng bằng **ASP.NET Core (.NET 10)** và **PostgreSQL 16** theo Clean Architecture đơn giản, tổ chức theo từng feature.

- **Live Swagger:** https://bookstore.hoanghiep.online/swagger (API chạy trên AWS EC2, xem [docs/deploy-ec2.md](docs/deploy-ec2.md); máy có thể được tắt ngoài giờ demo để tiết kiệm chi phí)
- **Swagger Docker local:** `http://localhost:8080/swagger` (bật ở mọi môi trường, tắt bằng `Swagger__Enabled=false`)
- **Health check:** `GET /health` hoặc `GET /api/v1/health`

---

## Tính năng chính

### Xác thực, Hồ sơ & Địa chỉ
- Đăng ký tài khoản, xác nhận email qua token dùng một lần (lưu hash SHA-256), gửi lại email xác nhận.
- Đăng nhập JWT Access Token (mặc định 15 phút) + Refresh Token (mặc định 7 ngày, lưu hash SHA-256 trong DB) có **rotation**; phát hiện dùng lại token đã bị thay sẽ thu hồi toàn bộ refresh token của user ([ADR 0002](docs/adr/0002-refresh-token-reuse-revokes-all-tokens.md)).
- Đăng xuất (thu hồi refresh token), quên mật khẩu, đặt lại mật khẩu, đổi mật khẩu.
- Xem/cập nhật hồ sơ cá nhân, upload/xóa ảnh đại diện; CRUD địa chỉ giao hàng và đặt địa chỉ mặc định. Địa chỉ dùng **hệ thống hành chính 2 cấp sau sáp nhập (1/7/2025)**: Tỉnh/Thành → Phường/Xã (34 tỉnh/thành, 3.321 phường/xã, không còn quận/huyện) kèm `AddressLine` (số nhà + đường); phường/xã phải thuộc đúng tỉnh đã chọn.
- Danh mục hành chính công khai (không phân trang vì dữ liệu nhỏ, cố định): `GET /api/v1/provinces`, `GET /api/v1/provinces/{code}/wards`; dữ liệu được seed idempotent từ file JSON nhúng sẵn khi khởi động.

### Catalog & Upload ảnh
- Public: tìm kiếm sách theo tiêu đề/tác giả/ISBN, lọc theo danh mục (gồm cả danh mục con), tác giả, nhà xuất bản, khoảng giá, trạng thái còn hàng, điểm đánh giá tối thiểu; sắp xếp và phân trang (`page`, `pageSize` mặc định 20, tối đa 100).
- Public: chi tiết sách theo `id` hoặc `slug` qua một endpoint `GET /api/v1/books/{idOrSlug}`, danh sách sách bán chạy (`/best-sellers`), sách mới (`/newest`), sách liên quan (`/{id}/related`), cùng endpoint đọc danh mục, tác giả, nhà xuất bản.
- Cache danh mục và sách nổi bật bằng `IMemoryCache` theo phân vùng, tự động invalidate khi admin cập nhật catalog hoặc khi đơn hàng/đánh giá làm thay đổi dữ liệu.
- Admin: CRUD danh mục (tối đa 2 cấp cha–con), tác giả, nhà xuất bản, sách (soft delete, gán nhiều tác giả, cờ `IsDiscontinued`).
- Upload ảnh sách (tối đa 6 ảnh/sách, đặt ảnh chính, sắp xếp thứ tự, xóa) và ảnh đại diện: kiểm tra **magic bytes** (chỉ jpg/png/webp, tối đa 5 MB), đặt tên GUID, giải mã & resize tối đa 1200px (kèm thumbnail 300px) sang WebP bằng `SixLabors.ImageSharp`, lưu qua `IFileStorage` (Local hoặc Cloudflare R2).

### Giỏ hàng, Wishlist & Coupon
- Giỏ hàng: xem giỏ (tính tạm tính theo `SellingPrice = DiscountPrice ?? Price`, đánh dấu item không hợp lệ, xem trước giảm giá coupon), thêm/sửa số lượng/xóa item, xóa toàn bộ giỏ.
- Wishlist: xem danh sách (phân trang), thêm (`POST /api/v1/wishlist/{bookId}`, idempotent), xóa (`DELETE /api/v1/wishlist/{bookId}`), chuyển item sang giỏ hàng (`POST /api/v1/wishlist/{bookId}/move-to-cart`).
- Email báo giảm giá: khi admin giảm giá bán của sách, mỗi người có sách đó trong wishlist (đã xác nhận email, đang hoạt động) nhận email qua outbox, ghi cùng transaction với giá mới.
- Coupon: Admin CRUD coupon (`Percent` hoặc `FixedAmount`, `MinOrderAmount`, `MaxDiscountAmount`, `UsageLimit`, `PerUserLimit`, soft delete); Customer kiểm tra/xem trước coupon trên giỏ hàng (`POST /api/v1/coupons/validate`).

### Đặt hàng, Thanh toán (COD & VNPay) & Đánh giá
- Checkout (`POST /api/v1/orders`) nguyên tử trong **một transaction**: kiểm tra sách, trừ tồn kho bằng câu cập nhật có điều kiện (chống âm kho khi mua song song), tăng `UsedCount` coupon nguyên tử, sinh mã đơn `BK{yyyyMMdd}-{NNNN}` theo giờ Việt Nam qua `OrderNumberCounter`, snapshot tên và giá sách, xóa giỏ, ghi email vào `EmailOutbox`.
- Hỗ trợ **COD** (tạo đơn `Processing` + `Unpaid`, đánh dấu `Paid` khi `Completed`) và **VNPay Sandbox** (tạo đơn `Pending` + `Unpaid`, hạn thanh toán mặc định 15 phút).
- Thanh toán VNPay: `POST /api/v1/payments/vnpay/create` tạo `PaymentTransaction` với `TxnRef` duy nhất cho mỗi lần thử và trả `paymentUrl` ký HMAC-SHA512; `GET /api/v1/payments/vnpay/return` chỉ xác thực chữ ký để hiển thị; `GET /api/v1/payments/vnpay/ipn` là nguồn sự thật duy nhất cập nhật đơn/giao dịch (idempotent, lưu `RawData`, xử lý thanh toán đến muộn theo [ADR 0001](docs/adr/0001-late-vnpay-payment-on-expired-order.md)).
- Hủy đơn (Customer hủy đơn VNPay `Pending` hoặc COD `Processing`; Admin hủy đơn `Pending`/`Processing`, đơn đã `Paid` chuyển `Refunded`) và hoàn tồn kho + hoàn lượt coupon trong transaction. Admin chuyển trạng thái đơn qua `PUT /api/v1/admin/orders/{id}/status` với `status` là `Shipping`, `Completed` hoặc `Cancelled` (kèm `reason` khi hủy), theo đúng state machine.
- Job nền hết hạn đơn (`ExpireOrdersWorker`): định kỳ quét đơn VNPay `Pending` + `Unpaid` quá `ExpiresAt`, khóa từng đơn trong transaction riêng để chuyển `Expired`, hoàn tồn kho, hoàn lượt coupon và ghi email thông báo.
- Job nền dọn dẹp dữ liệu (`DataCleanupWorker`, mỗi giờ, theo lô): xóa refresh token/email token hết hạn quá 7 ngày (refresh token đã thu hồi nhưng còn hạn được giữ lại để phát hiện dùng lại token, ADR 0002); xóa email `Sent` sau 30 ngày và `Failed` sau 90 ngày (nội dung email được xóa ngay khi gửi xong vì chứa token); xóa hẳn Book/Coupon đã xóa mềm quá 30 ngày nếu không còn đơn, review hay lượt dùng coupon tham chiếu (kèm xóa ảnh trên storage, best-effort); chuyển giao dịch VNPay `Pending` quá 24 giờ của đơn không còn chờ thanh toán sang `Expired` (IPN thành công đến muộn vẫn được ghi nhận, ADR 0001).
- Review: Customer có đơn `Completed` chứa sách mới được đánh giá (`POST /api/v1/books/{id}/reviews`, 1–5 sao, tiêu đề và nội dung tùy chọn, 1 review/sách/user, gắn với đơn `Completed` gần nhất chứa sách); sửa/xóa review của mình qua `PUT`/`DELETE /api/v1/reviews/{id}` (trừ review đang bị ẩn); tự động tính lại `AverageRating` và `ReviewCount` trong cùng transaction; Admin ẩn/hiện review qua `PUT /api/v1/admin/reviews/{id}/visibility` với `status` là `Visible` hoặc `Hidden`.

### Email Outbox, Thống kê Admin & Vận hành
- `EmailOutbox` + `EmailOutboxWorker`: ghi email vào DB trong cùng transaction nghiệp vụ, gửi bất đồng bộ qua SMTP (MailKit/Mailpit ở dev) hoặc Resend HTTP API (prod), retry tối đa 5 lần với exponential backoff, HTML-encode mọi biến template.
- Admin xem email outbox (`GET /api/v1/admin/email-outbox`, lọc `status`, không trả nội dung email vì có chứa token).
- Admin quản lý user (`GET /api/v1/admin/users`, lọc `role`, `isActive`, tìm theo email hoặc họ tên) và khóa/mở khóa (`PUT /api/v1/admin/users/{id}/active`); khóa thì thu hồi mọi refresh token, không khóa được tài khoản Admin.
- Thống kê Admin (`/api/v1/admin/stats`): tổng quan (`overview`), doanh thu theo ngày/tháng giờ Việt Nam (`revenue`, loại bỏ đơn `Expired`/`Cancelled`/hoàn tiền/late payment), top sách bán chạy (`top-books`).
- Bảo mật & quan sát: `ProblemDetails` (RFC 7807) kèm `traceId`, FluentValidation filter, Rate Limiting (`auth`, `global`, `coupon-validate`), CORS theo môi trường, Security Headers, Forwarded Headers cho reverse proxy, Serilog (console + file theo ngày) kèm `X-Correlation-Id`.

---

## Tech Stack

| Thành phần | Công nghệ |
|---|---|
| Runtime & Web | .NET 10, ASP.NET Core Web API (Controllers) |
| Database & ORM | PostgreSQL 16, EF Core 10 + Npgsql |
| Auth & Security | JWT Bearer (`Microsoft.IdentityModel.JsonWebTokens`), Refresh Token Rotation, Rate Limiting, Security Headers |
| Validation | FluentValidation |
| Logging | Serilog (Console + Rolling File), `X-Correlation-Id` |
| Email | MailKit (SMTP dev / Mailpit), Resend HTTP API (prod), Outbox Pattern (`BackgroundService`) |
| Lưu trữ & Xử lý ảnh | LocalFileStorage / Cloudflare R2 (`AWSSDK.S3`), `SixLabors.ImageSharp` 4.x |
| Thanh toán | VNPay Sandbox (HMAC-SHA512), COD |
| Cache | `IMemoryCache` (phân vùng theo `CatalogCacheRegion`) |
| API Docs | Swashbuckle (Swagger UI + Bearer JWT) |
| Testing | xUnit, NSubstitute, FluentAssertions, Testcontainers (PostgreSQL) |
| DevOps | Docker multi-stage, Docker Compose, GitHub Actions CI |

---

## Kiến trúc

Solution gồm 4 project chính và 2 test project theo Clean Architecture đơn giản, tổ chức theo feature:

```text
BookStore.slnx
├── src/
│   ├── BookStore.Domain/          # Entities, Enums, DomainException (không phụ thuộc project nào)
│   ├── BookStore.Application/     # Services theo feature, DTOs (record), Validators, Interfaces
│   ├── BookStore.Infrastructure/  # AppDbContext, EF Configurations, Migrations, VNPay, Email, Storage, Seed, Workers
│   └── BookStore.Api/             # Controllers mỏng, Middleware, GlobalExceptionHandler, Extensions, Program.cs
└── tests/
    ├── BookStore.UnitTests/
    └── BookStore.IntegrationTests/
```

Quy tắc phụ thuộc: `Api → Application + Infrastructure`, `Infrastructure → Application`, `Application → Domain`.

---

## Sơ đồ dữ liệu (ERD)

```mermaid
erDiagram
    Users ||--o{ RefreshTokens : has
    Users ||--o{ EmailTokens : has
    Users ||--o{ Addresses : has
    Provinces ||--o{ Wards : contains
    Provinces ||--o{ Addresses : province
    Wards ||--o{ Addresses : ward
    Users ||--o| Carts : owns
    Users ||--o{ WishlistItems : saves
    Users ||--o{ Orders : places
    Users ||--o{ CouponUsages : uses
    Users ||--o{ Reviews : writes
    Orders ||--o{ Reviews : verifies

    Categories ||--o{ Categories : parent_of
    Categories ||--o{ Books : categorizes
    Publishers ||--o{ Books : publishes
    Books ||--o{ BookAuthors : has
    Authors ||--o{ BookAuthors : writes
    Books ||--o{ BookImages : has
    Books ||--o{ CartItems : in_cart
    Books ||--o{ WishlistItems : in_wishlist
    Books ||--o{ OrderItems : ordered_in
    Books ||--o{ Reviews : reviewed_in

    Carts ||--o{ CartItems : contains
    Coupons ||--o{ Orders : applied_to
    Coupons ||--o{ CouponUsages : tracked_in
    Orders ||--o{ OrderItems : contains
    Orders ||--o| CouponUsages : consumes
    Orders ||--o{ PaymentTransactions : attempts

    Users {
        uuid Id PK
        string Email UK
        string PasswordHash
        string FullName
        string Phone
        string AvatarUrl
        string Role
        bool EmailConfirmed
        bool IsActive
        datetime CreatedAt
    }

    RefreshTokens {
        uuid Id PK
        uuid UserId FK
        string TokenHash UK
        datetime CreatedAt
        datetime ExpiresAt
        datetime RevokedAt
        string ReplacedByTokenHash
    }

    EmailTokens {
        uuid Id PK
        uuid UserId FK
        string Type
        string TokenHash UK
        datetime ExpiresAt
        datetime UsedAt
    }

    Addresses {
        uuid Id PK
        uuid UserId FK
        string ReceiverName
        string Phone
        string ProvinceCode FK
        string WardCode FK
        string AddressLine
        bool IsDefault
        datetime CreatedAt
    }

    Provinces {
        string Code PK
        string Name
    }

    Wards {
        string Code PK
        string Name
        string ProvinceCode FK
    }

    Categories {
        uuid Id PK
        string Name UK
        string Slug UK
        uuid ParentId FK
        datetime CreatedAt
        datetime UpdatedAt
    }

    Authors {
        uuid Id PK
        string Name UK
        string Bio
        datetime CreatedAt
        datetime UpdatedAt
    }

    Publishers {
        uuid Id PK
        string Name UK
        datetime CreatedAt
        datetime UpdatedAt
    }

    Books {
        uuid Id PK
        string Title
        string Slug UK
        string Isbn
        decimal Price
        decimal DiscountPrice
        int Stock
        int PublishedYear
        int Pages
        uuid CategoryId FK
        uuid PublisherId FK
        bool IsDiscontinued
        decimal AverageRating
        int ReviewCount
        int SoldCount
        bool IsDeleted
    }

    BookAuthors {
        uuid BookId PK,FK
        uuid AuthorId PK,FK
    }

    BookImages {
        uuid Id PK
        uuid BookId FK
        string Url
        string ThumbnailUrl
        int SortOrder
        bool IsPrimary
    }

    Carts {
        uuid Id PK
        uuid UserId FK,UK
    }

    CartItems {
        uuid Id PK
        uuid CartId FK
        uuid BookId FK
        int Quantity
    }

    WishlistItems {
        uuid Id PK
        uuid UserId FK
        uuid BookId FK
        datetime AddedAt
    }

    Coupons {
        uuid Id PK
        string Code UK
        string Type
        decimal Value
        decimal MinOrderAmount
        decimal MaxDiscountAmount
        int UsageLimit
        int UsedCount
        int PerUserLimit
        datetime StartsAt
        datetime ExpiresAt
        bool IsActive
        bool IsDeleted
    }

    CouponUsages {
        uuid Id PK
        uuid CouponId FK
        uuid UserId FK
        uuid OrderId FK,UK
        decimal DiscountAmount
        datetime UsedAt
    }

    Orders {
        uuid Id PK
        string OrderNumber UK
        uuid UserId FK
        string Status
        string PaymentMethod
        string PaymentStatus
        decimal Subtotal
        decimal DiscountAmount
        decimal ShippingFee
        decimal Total
        uuid CouponId FK
        string CouponCode
        datetime ExpiresAt
        datetime PaidAt
        datetime CancelledAt
    }

    OrderItems {
        uuid Id PK
        uuid OrderId FK
        uuid BookId FK
        string BookTitleSnapshot
        decimal UnitPrice
        int Quantity
        decimal LineTotal
    }

    PaymentTransactions {
        uuid Id PK
        uuid OrderId FK
        string Provider
        string TxnRef UK
        decimal Amount
        string Status
        string ProviderTransactionNo
        string ResponseCode
        string BankCode
        datetime PayDate
        jsonb RawData
    }

    OrderNumberCounters {
        date Date PK
        int LastValue
    }

    Reviews {
        uuid Id PK
        uuid BookId FK
        uuid UserId FK
        uuid OrderId FK
        int Rating
        string Title
        string Content
        string Status
    }

    EmailOutbox {
        uuid Id PK
        string ToEmail
        string Subject
        string Body
        string TemplateName
        string Status
        int RetryCount
        string LastError
        datetime ScheduledAt
        datetime SentAt
    }
```

---

## Luồng thanh toán VNPay

```mermaid
sequenceDiagram
    autonumber
    actor Customer as Customer / Browser
    participant API as BookStore API
    participant DB as PostgreSQL
    participant VNPay as VNPay Sandbox
    participant Job as ExpireOrdersWorker (PR #61)

    Customer->>API: POST /api/v1/orders (PaymentMethod = VNPay)
    API->>DB: Begin Transaction
    API->>DB: Trừ kho nguyên tử + tăng UsedCount coupon + sinh OrderNumber
    API->>DB: Lưu Order (Pending/Unpaid, ExpiresAt) + OrderItems + EmailOutbox + xóa giỏ
    DB-->>API: Commit
    API-->>Customer: 201 Created (orderId, orderNumber, expiresAt)

    Customer->>API: POST /api/v1/payments/vnpay/create { orderId }
    API->>DB: Lock Order FOR UPDATE, kiểm tra Pending/Unpaid và chưa quá ExpiresAt
    API->>DB: Tạo PaymentTransaction (Pending) với TxnRef duy nhất
    API->>API: Ký HMAC-SHA512 (vnp_Amount = Total x 100, vnp_ExpireDate = ExpiresAt UTC+7)
    API-->>Customer: 200 OK { paymentUrl, txnRef, expiresAt }

    Customer->>VNPay: Chuyển hướng tới paymentUrl & thanh toán

    VNPay->>API: GET /api/v1/payments/vnpay/ipn?vnp_...
    API->>API: Verify chữ ký HMAC-SHA512
    API->>DB: Lock Order FOR UPDATE + đọc PaymentTransaction theo vnp_TxnRef
    API->>API: So khớp số tiền (vnp_Amount / 100 == Order.Total) & kiểm tra idempotent
    alt Thanh toán thành công khi đơn còn Pending/Unpaid
        API->>DB: PaymentTransaction -> Succeeded, Order -> Processing/Paid, lưu RawData, queue email
        API-->>VNPay: 200 OK {"RspCode":"00","Message":"Confirm Success"}
    else Đơn đã Expired hoặc Cancelled (ADR 0001 - Late Payment)
        API->>DB: Giữ trạng thái đơn, đặt PaymentStatus = Paid, log cảnh báo hoàn tiền thủ công
        API-->>VNPay: 200 OK {"RspCode":"00","Message":"Confirm Success"}
    else Đã xác nhận trước đó
        API-->>VNPay: 200 OK {"RspCode":"02","Message":"Order already confirmed"}
    else Sai chữ ký / không thấy giao dịch / sai số tiền
        API-->>VNPay: 200 OK {"RspCode":"97|01|04","Message":"..."}
    end

    VNPay-->>Customer: Redirect về ReturnUrl kèm query vnp_*
    Customer->>API: GET /api/v1/payments/vnpay/return?vnp_...
    API->>API: Chỉ verify chữ ký & diễn giải mã phản hồi (KHÔNG sửa DB)
    API-->>Customer: 200 OK { isValidSignature, isSuccess, txnRef, amount, responseCode, message }

    opt Quá ExpiresAt mà chưa thanh toán
        Job->>DB: Mỗi chu kỳ lấy lô đơn VNPay Pending/Unpaid quá hạn
        Job->>DB: Mỗi đơn 1 transaction: Order -> Expired, hoàn kho, hoàn lượt coupon, queue email
    end
```

Luồng này đã được kiểm chứng end to end với **VNPay Sandbox** trên bản deploy: tạo URL thanh toán, IPN tự đến, đơn chuyển `Processing` + `Paid`, IPN lặp trả `02`.

### Kịch bản test VNPay

1. Đăng nhập tài khoản khách demo (`POST /api/v1/auth/login`), bấm **Authorize** trên Swagger và dán access token.
2. Thêm sách vào giỏ: `POST /api/v1/cart/items` với `{ "bookId": "...", "quantity": 1 }`.
3. Lấy địa chỉ (`GET /api/v1/me/addresses`) hoặc tạo mới (`POST /api/v1/me/addresses`).
4. Checkout: `POST /api/v1/orders` với `{ "addressId": "...", "paymentMethod": "VNPay" }`. Đơn ở trạng thái `Pending` + `Unpaid`.
5. Tạo URL thanh toán: `POST /api/v1/payments/vnpay/create` với `{ "orderId": "..." }`, mở `paymentUrl` trên trình duyệt.
6. Chọn ngân hàng **NCB** và nhập thẻ test trong tài liệu VNPay Sandbox (tại thời điểm viết: số thẻ `9704198526191432198`, tên `NGUYEN VAN A`, ngày phát hành `07/15`, OTP `123456`).
7. Sau khi trả tiền, `GET /api/v1/orders/{id}` phải cho `Processing` + `Paid` (IPN đã đến; ReturnUrl không đổi trạng thái).
8. Thử IPN lặp: lấy chuỗi query `vnp_*` trên URL redirect về ReturnUrl, gọi `GET /api/v1/payments/vnpay/ipn?<chuỗi đó>`. Kết quả phải là `{"RspCode":"02","Message":"Order already confirmed"}`.
9. Thử sai chữ ký: sửa một tham số (ví dụ `vnp_Amount`) rồi gọi lại IPN. Kết quả phải là `{"RspCode":"97","Message":"Invalid signature"}`.

---

## Hướng dẫn chạy

### 1. Chạy bằng Docker Compose (khuyên dùng)

Docker Compose khởi chạy đầy đủ 3 service: `db` (PostgreSQL 16), `mailpit` (SMTP + Web UI) và `api` (.NET 10 Release).

**Lưu ý bắt buộc về giấy phép ImageSharp:** `Dockerfile` build bản `Release`, nên `SixLabors.ImageSharp` 4.x yêu cầu biến môi trường `SixLaborsLicenseKey` được truyền vào bước `dotnet publish` qua BuildKit secret (xem [docs/imagesharp-license.md](docs/imagesharp-license.md)). Không commit khóa này vào Git.

1. Tạo khóa từ [sixlabors.com/pricing](https://sixlabors.com/pricing/) (có gói miễn phí cho open source) và xuất biến môi trường hoặc đặt trong file `.env` ở gốc repo:
   ```bash
   # Bash / Linux / macOS
   export SixLaborsLicenseKey="<your-sixlabors-license-key>"
   ```
   ```powershell
   # PowerShell (Windows)
   $env:SixLaborsLicenseKey="<your-sixlabors-license-key>"
   ```
2. Khởi chạy toàn bộ stack từ máy sạch:
   ```bash
   docker compose up --build
   ```
   `api` tự động chạy EF Core migrations (`Database__AutoMigrate=true`), seed Admin, khách hàng demo, 8 danh mục (2 cấp), 12 tác giả, 5 nhà xuất bản, 32 đầu sách và 3 coupon ở môi trường `Development`.
3. Truy cập:
   - Swagger UI: `http://localhost:8080/swagger`
   - Health check: `http://localhost:8080/health`
   - Mailpit UI (xem email xác nhận/đặt hàng): `http://localhost:8025`

### 2. Chạy local bằng .NET CLI

Yêu cầu: [.NET 10 SDK](https://dotnet.microsoft.com/) và Docker.

1. Khởi chạy PostgreSQL và Mailpit:
   ```bash
   docker compose up -d db mailpit
   ```
2. Sao chép `.env.example` và cấu hình User Secrets (dev) hoặc biến môi trường (tối thiểu cần `Jwt__Issuer`, `Jwt__Audience`, `Jwt__Secret` dài tối thiểu 32 ký tự):
   ```bash
   dotnet user-secrets init --project src/BookStore.Api
   dotnet user-secrets set "Jwt:Issuer" "BookStore.Api" --project src/BookStore.Api
   dotnet user-secrets set "Jwt:Audience" "BookStore.Client" --project src/BookStore.Api
   dotnet user-secrets set "Jwt:Secret" "<dev-secret-at-least-32-characters-long>" --project src/BookStore.Api
   dotnet user-secrets set "Admin:Email" "admin@bookstore.local" --project src/BookStore.Api
   dotnet user-secrets set "Admin:Password" "Admin1234" --project src/BookStore.Api
   ```
   *(Tùy chọn)* Bật seed dữ liệu demo khi khởi động local:
   ```bash
   dotnet user-secrets set "DemoSeed:Enabled" "true" --project src/BookStore.Api
   dotnet user-secrets set "DemoSeed:CustomerEmail" "customer@bookstore.local" --project src/BookStore.Api
   dotnet user-secrets set "DemoSeed:CustomerPassword" "Customer1234" --project src/BookStore.Api
   ```
3. Áp dụng EF Core migrations và chạy API:
   ```bash
   dotnet ef database update -p src/BookStore.Infrastructure -s src/BookStore.Api
   dotnet run --project src/BookStore.Api
   ```
4. Truy cập Swagger tại `http://localhost:5018/swagger` và Mailpit tại `http://localhost:8025`.

---

## Tài khoản & Coupon demo

Khi chạy `docker compose up --build` với cấu hình mặc định (hoặc bật `DemoSeed` + `Admin`), hệ thống tạo sẵn các tài khoản và coupon sau (chỉ ở môi trường `Development` / `Staging` / `Demo`, idempotent, không ghi đè dữ liệu đã sửa):

| Loại | Thông tin mặc định | Ghi chú |
|---|---|---|
| **Admin** | `admin@bookstore.local` / `Admin1234` | Đổi qua `Admin__Email` & `Admin__Password` |
| **Customer** | `customer@bookstore.local` / `Customer1234` | Đã xác nhận email; đổi qua `DemoSeed__CustomerEmail` & `DemoSeed__CustomerPassword` |
| **Coupon `WELCOME10`** | Giảm 10%, tối đa 50.000đ, đơn tối thiểu 100.000đ | Không giới hạn tổng lượt, tối đa 1 lượt/khách |
| **Coupon `BOOK20K`** | Giảm 20.000đ, đơn tối thiểu 150.000đ | Giới hạn 200 lượt, tối đa 2 lượt/khách |
| **Coupon `VIP25`** | Giảm 25%, tối đa 100.000đ, đơn tối thiểu 300.000đ | Giới hạn 50 lượt, tối đa 1 lượt/khách |

---

## Biến môi trường

Xem file mẫu [.env.example](.env.example) và các tài liệu cấu hình chi tiết trong `docs/`.

| Biến môi trường | Mặc định / Bắt buộc | Mô tả | Tài liệu |
|---|---|---|---|
| `ConnectionStrings__Default` | Bắt buộc (`appsettings.Development.json` có chuỗi local) | Chuỗi kết nối PostgreSQL | [PRD.md](PRD.md) |
| `Jwt__Issuer` | Bắt buộc | Issuer cho JWT access token | — |
| `Jwt__Audience` | Bắt buộc | Audience cho JWT access token | — |
| `Jwt__Secret` | Bắt buộc (>= 32 ký tự) | Khóa ký HS256; không hard-code hoặc commit | — |
| `Jwt__AccessTokenMinutes` | `15` | Thời hạn Access Token (phút) | — |
| `Jwt__RefreshTokenDays` | `7` | Thời hạn Refresh Token (ngày) | — |
| `Auth__ConfirmEmailUrl` | `http://localhost:3000/confirm-email` | URL nhận `?token=...` để xác nhận email | — |
| `Auth__ResetPasswordUrl` | `http://localhost:3000/reset-password` | URL nhận `?token=...` để đặt lại mật khẩu | — |
| `Admin__Email` | Để trống = không seed | Email tài khoản Admin seed khi khởi động | — |
| `Admin__Password` | Để trống = không seed (>= 8 ký tự) | Mật khẩu tài khoản Admin seed khi khởi động | — |
| `Database__AutoMigrate` | `false` (`true` trong Docker Compose) | Tự chạy `MigrateAsync()` khi khởi động | — |
| `DemoSeed__Enabled` | `false` (`true` trong Docker Compose) | Bật seed danh mục, 32 sách, coupon, customer (chỉ ở `Development`/`Staging`/`Demo`) | — |
| `DemoSeed__CustomerEmail` | Để trống = bỏ qua user demo | Email tài khoản Customer demo | — |
| `DemoSeed__CustomerPassword` | Để trống = bỏ qua user demo (>= 8 ký tự) | Mật khẩu tài khoản Customer demo | — |
| `Email__Provider` | `Smtp` (`Smtp` hoặc `Resend`) | Chọn kênh gửi email cho `EmailOutboxWorker` | [docs/resend-email.md](docs/resend-email.md) |
| `Email__From` | `noreply@bookstore.local` | Địa chỉ người gửi (bắt buộc xác minh domain khi dùng `Resend`) | [docs/resend-email.md](docs/resend-email.md) |
| `Smtp__Host` / `Smtp__Port` | `localhost` / `1025` | Máy chủ và cổng SMTP (dev dùng Mailpit) | — |
| `Resend__ApiKey` | Bắt buộc khi `Email__Provider=Resend` | API key của Resend | [docs/resend-email.md](docs/resend-email.md) |
| `Resend__BaseUrl` | `https://api.resend.com` | Base URL của Resend API | [docs/resend-email.md](docs/resend-email.md) |
| `Storage__Provider` | `Local` (`Local` hoặc `R2`) | Chọn nơi lưu ảnh sách và avatar | [docs/r2-storage.md](docs/r2-storage.md) |
| `Storage__Local__Path` | `uploads` | Thư mục lưu file local (tính từ content root) | — |
| `R2__AccountId`, `R2__AccessKeyId`, `R2__SecretAccessKey`, `R2__BucketName`, `R2__PublicBaseUrl` | Bắt buộc khi `Storage__Provider=R2` | Thông tin kết nối và domain công khai Cloudflare R2 | [docs/r2-storage.md](docs/r2-storage.md) |
| `VnPay__TmnCode`, `VnPay__HashSecret`, `VnPay__BaseUrl`, `VnPay__ReturnUrl` | Trống cả 4 = tắt VNPay (trả 503); điền thiếu = lỗi khởi động | Cấu hình cổng thanh toán VNPay Sandbox | [docs/vnpay-configuration.md](docs/vnpay-configuration.md) |
| `VnPay__IpnUrl` | Tùy chọn | Ghi nhớ URL IPN đã đăng ký trong cổng merchant VNPay | [docs/vnpay-configuration.md](docs/vnpay-configuration.md) |
| `Order__PendingExpiryMinutes` | `15` (1–1440) | Số phút giữ đơn VNPay `Pending` trước khi hết hạn | [docs/vnpay-configuration.md](docs/vnpay-configuration.md) |
| `Order__ExpiryJobIntervalSeconds` | `60` *(PR #61)* | Chu kỳ chạy job hết hạn đơn | — |
| `Order__ExpiryJobBatchSize` | `50` (tối đa 500) *(PR #61)* | Số đơn tối đa xử lý mỗi lô trong job hết hạn | — |
| `Cleanup__IntervalMinutes` | `60` | Chu kỳ chạy job dọn dẹp dữ liệu | — |
| `Cleanup__BatchSize` | `500` (tối đa 5000) | Số dòng tối đa xử lý mỗi lô | — |
| `Cleanup__TokenRetentionDays` | `7` | Giữ refresh/email token đã hết hạn thêm bao nhiêu ngày | — |
| `Cleanup__OutboxSentRetentionDays` / `Cleanup__OutboxFailedRetentionDays` | `30` / `90` | Số ngày giữ email outbox đã gửi / gửi lỗi | — |
| `Cleanup__SoftDeleteRetentionDays` | `30` | Số ngày giữ Book/Coupon đã xóa mềm trước khi xóa hẳn | — |
| `Cleanup__StalePaymentHours` | `24` | Sau bao nhiêu giờ giao dịch VNPay `Pending` bị đánh dấu `Expired` | — |
| `Shipping__Fee` | `30000` | Phí giao hàng cố định (VND) | — |
| `Shipping__FreeThreshold` | `300000` | Ngưỡng subtotal sau giảm được miễn phí ship (VND) | — |
| `CatalogCache__Expiration` | `00:05:00` | Thời gian sống cache danh mục & sách nổi bật | — |
| `CatalogCache__MaxEntries` | `1000` | Số entry tối đa trong cache catalog | — |
| `App__PublicBaseUrl` | Tùy chọn | Biến mẫu trong `.env.example` cho URL công khai ứng dụng | — |
| `SixLaborsLicenseKey` | Bắt buộc khi build `Release` / Docker | Khóa license `SixLabors.ImageSharp` 4.x | [docs/imagesharp-license.md](docs/imagesharp-license.md) |
| `RateLimiting__Enabled` | `true` (`false` chỉ được ở `Development`/`Testing`) | Bật/tắt toàn bộ rate limiting | [docs/forwarded-headers.md](docs/forwarded-headers.md) |
| `RateLimiting__AuthPermitLimit` | `5` | Giới hạn req/phút/IP cho các endpoint auth | [docs/forwarded-headers.md](docs/forwarded-headers.md) |
| `RateLimiting__GlobalPermitLimit` | `100` | Giới hạn req/phút/user hoặc IP toàn cục | [docs/forwarded-headers.md](docs/forwarded-headers.md) |
| `RateLimiting__CouponValidatePermitLimit` | `10` | Giới hạn req/phút/user cho kiểm tra coupon | [docs/forwarded-headers.md](docs/forwarded-headers.md) |
| `Cors__AllowedOrigins` | `http://localhost:3000` ở Dev; trống ở Prod | Danh sách origin được phép (cấm `*` ngoài Development) | [docs/forwarded-headers.md](docs/forwarded-headers.md) |
| `ForwardedHeaders__KnownProxies`, `ForwardedHeaders__KnownNetworks`, `ForwardedHeaders__ForwardLimit` | Trống (chỉ tin loopback) / `1` | IP/CIDR proxy tin cậy để đọc `X-Forwarded-For`/`X-Forwarded-Proto` | [docs/forwarded-headers.md](docs/forwarded-headers.md) |

---

## Cách chạy test

Integration test sử dụng **Testcontainers** để tự khởi chạy container `postgres:16`, nên máy chạy test cần Docker đang hoạt động.

```bash
# Chạy toàn bộ unit test + integration test
dotnet test

# Chỉ chạy unit test (nhanh, không cần Docker)
dotnet test tests/BookStore.UnitTests/BookStore.UnitTests.csproj

# Chỉ chạy integration test (cần Docker)
dotnet test tests/BookStore.IntegrationTests/BookStore.IntegrationTests.csproj

# Kiểm tra code format
dotnet format --verify-no-changes
```

Khi build/test ở cấu hình `Release`, cần đặt `SixLaborsLicenseKey` theo [docs/imagesharp-license.md](docs/imagesharp-license.md).

---

## Hạn chế đã biết

- **Tìm kiếm tiếng Việt có dấu:** tìm kiếm sách hiện phân biệt dấu (không phân biệt hoa thường), nên `lap trinh` chưa khớp `Lập trình` (xem [docs/known-limitations.md](docs/known-limitations.md)).
- **VNPay IPN khi chạy local:** VNPay Sandbox gọi IPN qua HTTPS từ Internet vào endpoint `GET /api/v1/payments/vnpay/ipn`, nên khi test IPN ở máy cá nhân cần expose API qua tunnel (như ngrok hoặc cloudflared) và khai báo đúng URL trên cổng merchant VNPay (xem [docs/vnpay-configuration.md](docs/vnpay-configuration.md)).
- **Build Release / Docker cần license ImageSharp:** `SixLabors.ImageSharp` 4.x chỉ cho phép build không cần khóa ở `Debug`; bản `Release` và Docker build yêu cầu `SixLaborsLicenseKey` (xem [docs/imagesharp-license.md](docs/imagesharp-license.md)).
- **Lưu trữ & SMTP trên nền tảng free tier:** nhiều dịch vụ free tier chặn cổng SMTP và xóa file local khi restart container; ở production nên chuyển sang `Email__Provider=Resend` và `Storage__Provider=R2`, đồng thời lưu ý cold start khi free tier ngủ.
- **Access token sau khi khóa user:** khóa tài khoản thu hồi ngay mọi refresh token, nhưng access token JWT đã phát vẫn dùng được tới khi hết hạn (tối đa 15 phút).
- **Job nền chạy nhiều instance:** `EmailOutboxWorker` và `ExpireOrdersWorker` chưa có khóa giữa nhiều instance (ví dụ `SELECT ... FOR UPDATE SKIP LOCKED`), nên chạy nhiều bản API cùng lúc có thể gửi email trùng. Bản deploy hiện chỉ chạy một instance.
- **Job dọn dẹp:** email gửi lỗi (`Failed`) vẫn giữ nội dung, có thể chứa token, tới khi bị xóa sau 90 ngày; giao dịch VNPay `Expired` không bị xóa vì là dấu vết đối soát.
- **Địa chỉ cũ:** migration sang địa chỉ 2 cấp xóa toàn bộ địa chỉ đã lưu của user (không ánh xạ được text tự do sang mã tỉnh/phường); snapshot địa chỉ trong đơn cũ vẫn giữ nguyên.
- **Rate limiter trên IPN:** giới hạn chung (100 request/phút/IP) vẫn áp lên `GET /api/v1/payments/vnpay/ipn`; nếu VNPay gọi dồn nhiều IPN từ cùng IP thì có thể bị chặn tạm thời và VNPay sẽ gọi lại.

---

## Hướng phát triển

- Hỗ trợ tìm kiếm không dấu bằng extension `unaccent` của PostgreSQL.
- Khóa giữa nhiều instance cho job nền để chạy được nhiều bản API.
- Thu hồi access token ngay khi khóa user (kiểm tra `IsActive` theo phiên hoặc danh sách token bị thu hồi).
- Bổ sung trang frontend hoặc client mẫu kết nối các luồng Checkout, VNPay và Swagger.
