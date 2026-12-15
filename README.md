# BookStore API

Backend RESTful API hoàn chỉnh cho hệ thống bán sách trực tuyến, xây dựng bằng **ASP.NET Core (.NET 10)** và **PostgreSQL 16** theo **Clean Architecture** tổ chức theo feature. Dự án tập trung vào tính đúng đắn dữ liệu (concurrency-safe checkout), bảo mật xác thực, tích hợp thanh toán **VNPay** chuẩn production và kiểm thử tự động (**706 unit tests** + **integration tests với Testcontainers**).

- **Live Frontend (Vercel):** https://bookstore-frontend-azure-five.vercel.app _(Next.js, gọi API qua proxy `/api`, xem `frontend/README.md` và `docs/adr/0004-frontend-bff-proxy.md`)_
- **Live Swagger (AWS EC2):** https://bookstore.hoanghiep.online/swagger _(deploy tự động lên AWS EC2 qua GitHub Actions; instance có thể tắt ngoài giờ demo để tiết kiệm chi phí)_
- **Swagger Docker local:** `http://localhost:8080/swagger`
- **Health Check:** `GET /health` · `GET /api/v1/health`

---

## Điểm nhấn kỹ thuật (Engineering Highlights)

| Vấn đề | Giải pháp thiết kế |
|---|---|
| **Tranh chấp tồn kho & coupon khi mua song song** | Trừ tồn kho và tăng `UsedCount` bằng câu SQL cập nhật có điều kiện (atomic) trong cùng transaction checkout, tuyệt đối không đọc-rồi-ghi; chống âm kho khi nhiều request đặt cùng lúc. |
| **Thanh toán VNPay & IPN trùng lặp / đến muộn** | Ký/xác thực **HMAC-SHA512** (sắp xếp tham số ordinal), tách biệt `ReturnUrl` (chỉ hiển thị) và `IPN` (nguồn sự thật duy nhất, idempotent, lưu `RawData`). Nếu IPN thành công đến sau khi đơn đã `Expired` và hoàn kho, hệ thống vẫn ghi nhận giao dịch `Paid` để đối soát/hoàn tiền thủ công, không tự mở lại đơn. |
| **Bảo mật JWT & chống đánh cắp phiên** | Access Token (15 phút) + Refresh Token (7 ngày) lưu hash SHA-256 trong DB; áp dụng **Refresh Token Rotation** và tự động thu hồi toàn bộ refresh token của user nếu phát hiện dùng lại token cũ đã bị thay. |
| **Gửi email tin cậy không mất dữ liệu** | **Transactional Outbox Pattern**: ghi `EmailOutbox` trong cùng transaction nghiệp vụ; `EmailOutboxWorker` gửi bất đồng bộ qua MailKit (dev) hoặc Resend HTTP API (prod) với exponential backoff tối đa 5 lần, xóa body chứa token ngay sau khi gửi. |
| **Upload & tối ưu ảnh an toàn** | Kiểm tra **magic bytes** (chỉ nhận jpg/png/webp, tối đa 5 MB), đổi tên GUID, giải mã và resize tối đa 1200px + thumbnail 300px sang WebP bằng `SixLabors.ImageSharp`, trừu tượng hóa qua `IFileStorage` (Local hoặc Cloudflare R2). |
| **Tác vụ nền idempotent & dọn dẹp dữ liệu** | `ExpireOrdersWorker` (mỗi phút) hoàn kho/coupon cho đơn quá hạn theo từng transaction độc lập; `DataCleanupWorker` (mỗi giờ) dọn token hết hạn (>7 ngày), outbox cũ (30/90 ngày), dữ liệu xóa mềm (>30 ngày) và giao dịch VNPay treo (>24 giờ). |
| **Kiểm thử & CI/CD** | **706 unit tests** (xUnit, NSubstitute, FluentAssertions) + **Integration tests** chạy trên PostgreSQL thật qua **Testcontainers**; pipeline GitHub Actions ([CI](.github/workflows/ci.yml) · [CD](.github/workflows/cd.yml)) tự động build, test và deploy lên AWS EC2. |

---

## Tech Stack

| Thành phần | Công nghệ |
|---|---|
| **Runtime & Web** | .NET 10, ASP.NET Core Web API (Controllers) |
| **Database & ORM** | PostgreSQL 16, Entity Framework Core 10 + Npgsql |
| **Auth & Security** | JWT Bearer, Refresh Token Rotation (SHA-256), Rate Limiting, CORS, Security Headers, Forwarded Headers |
| **Validation & Errors** | FluentValidation (filter tự động), RFC 7807 `ProblemDetails` kèm `traceId` |
| **Logging** | Serilog (Console + Rolling File) kèm `X-Correlation-Id` |
| **Email** | MailKit (SMTP dev / Mailpit), Resend HTTP API (prod), Outbox `BackgroundService` |
| **Storage & Media** | Local File Storage / Cloudflare R2 (`AWSSDK.S3`), `SixLabors.ImageSharp` 4.x |
| **Payment** | VNPay Sandbox (HMAC-SHA512), COD |
| **Cache & Docs** | `IMemoryCache` (phân vùng theo `CatalogCacheRegion`), Swashbuckle Swagger UI |
| **Testing & DevOps** | xUnit, NSubstitute, FluentAssertions, Testcontainers (`postgres:16`), Docker multi-stage, GitHub Actions |

---

## Kiến trúc hệ thống

> Repo gồm hai phần: `backend/` (ASP.NET Core API, mô tả bên dưới) và `frontend/` (Next.js, xem `frontend/README.md` và `docs/adr/0004-frontend-bff-proxy.md`).

Solution gồm 4 project chính và 2 test project theo Clean Architecture, tổ chức code **theo feature** (`Auth`, `Books`, `Cart`, `Orders`, `Payments`, `Reviews`, ...):

```text
backend/
├── BookStore.slnx
├── src/
│   ├── BookStore.Domain/          # Entities, Enums, DomainException (không phụ thuộc project nào)
│   ├── BookStore.Application/     # Services theo feature, DTOs (record), Validators, Interfaces
│   ├── BookStore.Infrastructure/  # AppDbContext, EF Configurations, Migrations, VNPay, Email, Storage, Seed, Workers
│   └── BookStore.Api/             # Controllers mỏng, Middleware, GlobalExceptionHandler, Program.cs
└── tests/
    ├── BookStore.UnitTests/       # 706 unit tests (Domain, VnPayLibrary, Validators, Services)
    └── BookStore.IntegrationTests/# End-to-end API tests với WebApplicationFactory + Testcontainers PostgreSQL
```

**Quy tắc phụ thuộc:** `Api → Application + Infrastructure` · `Infrastructure → Application` · `Application → Domain`.

---

## Tính năng chính

- **Xác thực, Hồ sơ & Địa chỉ 2 cấp:** Đăng ký, xác nhận email (token dùng 1 lần), đăng nhập JWT + Refresh Token Rotation, quên/đặt lại/đổi mật khẩu; quản lý hồ sơ, avatar và sổ địa chỉ theo **hệ thống hành chính 2 cấp Việt Nam (1/7/2025: 34 tỉnh/thành, 3.321 phường/xã)** seed tự động khi khởi động.
- **Catalog, Tìm kiếm & Ảnh:** Tìm kiếm/lọc đa tiêu chí (danh mục cha–con, tác giả, NXB, khoảng giá, còn hàng, rating), chi tiết theo `id` hoặc `slug`, best-sellers/newest/related có cache phân vùng tự invalidate; Admin CRUD catalog (soft delete) và quản lý tối đa 6 ảnh/sách.
- **Giỏ hàng, Wishlist & Coupon:** Quản lý giỏ hàng theo giá bán hiện hành (`DiscountPrice ?? Price`), xem trước giảm giá coupon; Wishlist kèm email thông báo tự động qua outbox khi sách giảm giá; Coupon (`Percent` / `FixedAmount`) kiểm tra hạn mức toàn cục và giới hạn theo user.
- **Đặt hàng, VNPay/COD & Đánh giá:** Checkout nguyên tử trong 1 transaction, sinh mã đơn `BK{yyyyMMdd}-{NNNN}` theo giờ Việt Nam, snapshot giá/tên sách; hủy đơn & chuyển trạng thái theo state machine; chỉ user có đơn `Completed` mới được review (1 review/sách/user), tự động tính lại `AverageRating` & `ReviewCount`.
- **Quản trị & Quan sát:** Thống kê tổng quan, doanh thu theo ngày/tháng (giờ VN) và top sách bán chạy; quản lý khóa/mở khóa user, kiểm duyệt review, theo dõi `EmailOutbox`.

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

## Hướng dẫn chạy

### 1. Chạy bằng Docker Compose (khuyên dùng)

Docker Compose khởi chạy đầy đủ `db` (PostgreSQL 16), `mailpit` (SMTP + Web UI) và `api` (.NET 10 Release).

> **Lưu ý:** `SixLabors.ImageSharp` 4.x bản `Release` yêu cầu biến `SixLaborsLicenseKey` (có gói miễn phí cho open source tại [sixlabors.com/pricing](https://sixlabors.com/pricing/)).

```bash
# 1. Đặt khóa ImageSharp (hoặc khai báo trong file .env)
export SixLaborsLicenseKey="<your-sixlabors-license-key>"

# 2. Khởi chạy toàn bộ stack (tự động migrate & seed dữ liệu demo)
docker compose up --build
```

- **Swagger UI:** `http://localhost:8080/swagger`
- **Health check:** `http://localhost:8080/health`
- **Mailpit UI (xem email xác nhận / đơn hàng):** `http://localhost:8025`

### 2. Chạy local bằng .NET CLI

Yêu cầu [.NET 10 SDK](https://dotnet.microsoft.com/) và Docker.

```bash
# 1. Khởi chạy PostgreSQL và Mailpit
docker compose up -d db mailpit

# 2. Cấu hình User Secrets tối thiểu
dotnet user-secrets init --project backend/src/BookStore.Api
dotnet user-secrets set "Jwt:Issuer" "BookStore.Api" --project backend/src/BookStore.Api
dotnet user-secrets set "Jwt:Audience" "BookStore.Client" --project backend/src/BookStore.Api
dotnet user-secrets set "Jwt:Secret" "<dev-secret-at-least-32-characters-long>" --project backend/src/BookStore.Api
dotnet user-secrets set "Admin:Email" "admin@bookstore.local" --project backend/src/BookStore.Api
dotnet user-secrets set "Admin:Password" "Admin1234" --project backend/src/BookStore.Api
dotnet user-secrets set "DemoSeed:Enabled" "true" --project backend/src/BookStore.Api

# 3. Migrate & chạy API
dotnet ef database update -p backend/src/BookStore.Infrastructure -s backend/src/BookStore.Api
dotnet run --project backend/src/BookStore.Api
```

Truy cập Swagger tại `http://localhost:5018/swagger` và Mailpit tại `http://localhost:8025`.

---

## Tài khoản & Coupon demo

Khi chạy Docker Compose hoặc bật `DemoSeed` (chỉ áp dụng ở `Development`/`Staging`/`Demo`, seed idempotent):

| Loại | Thông tin mặc định | Ghi chú |
|---|---|---|
| **Admin** | `admin@bookstore.local` / `Admin1234` | Đổi qua `Admin__Email`, `Admin__Password` |
| **Customer** | `customer@bookstore.local` / `Customer1234` | Đã xác nhận email; đổi qua `DemoSeed__CustomerEmail`, `DemoSeed__CustomerPassword` |
| **Coupon `WELCOME10`** | Giảm 10%, tối đa 50.000đ, đơn tối thiểu 100.000đ | Không giới hạn tổng lượt, tối đa 1 lượt/khách |
| **Coupon `BOOK20K`** | Giảm 20.000đ, đơn tối thiểu 150.000đ | Giới hạn 200 lượt, tối đa 2 lượt/khách |
| **Coupon `VIP25`** | Giảm 25%, tối đa 100.000đ, đơn tối thiểu 300.000đ | Giới hạn 50 lượt, tối đa 1 lượt/khách |
| **Coupon `SUMMER15`** | Giảm 15%, tối đa 60.000đ, đơn tối thiểu 200.000đ | Giới hạn 300 lượt, tối đa 1 lượt/khách |
| **Coupon `TECH50K`** | Giảm 50.000đ, đơn tối thiểu 500.000đ | Giới hạn 100 lượt, tối đa 1 lượt/khách |
| **Coupon `NEWUSER30`** | Giảm 30.000đ, đơn tối thiểu 200.000đ | Không giới hạn tổng lượt, tối đa 1 lượt/khách |

---

## Biến môi trường

Xem file mẫu [.env.example](.env.example).

<details>
<summary>Xem bảng biến môi trường đầy đủ</summary>

| Biến môi trường | Mặc định / Bắt buộc | Mô tả |
|---|---|---|
| `ConnectionStrings__Default` | Bắt buộc (`appsettings.Development.json` có chuỗi local) | Chuỗi kết nối PostgreSQL |
| `Jwt__Issuer` | Bắt buộc | Issuer cho JWT access token |
| `Jwt__Audience` | Bắt buộc | Audience cho JWT access token |
| `Jwt__Secret` | Bắt buộc (>= 32 ký tự) | Khóa ký HS256; không commit vào Git |
| `Jwt__AccessTokenMinutes` | `15` | Thời hạn Access Token (phút) |
| `Jwt__RefreshTokenDays` | `7` | Thời hạn Refresh Token (ngày) |
| `Auth__ConfirmEmailUrl` | `http://localhost:3000/confirm-email` | URL nhận `?token=...` để xác nhận email |
| `Auth__ResetPasswordUrl` | `http://localhost:3000/reset-password` | URL nhận `?token=...` để đặt lại mật khẩu |
| `Admin__Email` / `Admin__Password` | Để trống = không seed | Tài khoản Admin seed khi khởi động |
| `Database__AutoMigrate` | `false` (`true` trong Docker Compose) | Tự chạy `MigrateAsync()` khi khởi động |
| `DemoSeed__Enabled` | `false` (`true` trong Docker Compose) | Bật seed danh mục, hơn 100 sách (ISBN, năm xuất bản, số trang và ảnh bìa lấy từ Open Library), coupon, customer |
| `DemoSeed__CustomerEmail` / `DemoSeed__CustomerPassword` | Để trống = bỏ qua user demo | Tài khoản Customer demo |
| `Email__Provider` | `Smtp` (`Smtp` hoặc `Resend`) | Kênh gửi email cho `EmailOutboxWorker` |
| `Email__From` | `noreply@bookstore.local` | Địa chỉ người gửi (cần verify domain nếu dùng `Resend`) |
| `Smtp__Host` / `Smtp__Port` | `localhost` / `1025` | Máy chủ và cổng SMTP (dev dùng Mailpit) |
| `Resend__ApiKey` / `Resend__BaseUrl` | Bắt buộc khi `Email__Provider=Resend` | API key và Base URL của Resend |
| `Storage__Provider` | `Local` (`Local` hoặc `R2`) | Nơi lưu ảnh sách và avatar |
| `Storage__Local__Path` | `uploads` | Thư mục lưu file local |
| `R2__AccountId`, `R2__AccessKeyId`, `R2__SecretAccessKey`, `R2__BucketName`, `R2__PublicBaseUrl` | Bắt buộc khi `Storage__Provider=R2` | Cấu hình Cloudflare R2 |
| `VnPay__TmnCode`, `VnPay__HashSecret`, `VnPay__BaseUrl`, `VnPay__ReturnUrl` | Trống cả 4 = tắt VNPay (trả 503) | Cấu hình cổng thanh toán VNPay Sandbox |
| `VnPay__IpnUrl` | Tùy chọn | Ghi nhớ URL IPN đã đăng ký trên merchant VNPay |
| `Order__PendingExpiryMinutes` | `15` (1–1440) | Số phút giữ đơn VNPay `Pending` trước khi hết hạn |
| `Order__ExpiryJobIntervalSeconds` / `Order__ExpiryJobBatchSize` | `60` / `50` | Chu kỳ (giây) và kích thước lô job hết hạn đơn |
| `Cleanup__IntervalMinutes` / `Cleanup__BatchSize` | `60` / `500` | Chu kỳ (phút) và kích thước lô job dọn dẹp |
| `Cleanup__TokenRetentionDays` | `7` | Số ngày giữ token hết hạn trước khi xóa |
| `Cleanup__OutboxSentRetentionDays` / `Cleanup__OutboxFailedRetentionDays` | `30` / `90` | Số ngày giữ email outbox đã gửi / gửi lỗi |
| `Cleanup__SoftDeleteRetentionDays` / `Cleanup__StalePaymentHours` | `30` / `24` | Thời hạn giữ dữ liệu xóa mềm / giao dịch VNPay treo |
| `Shipping__Fee` / `Shipping__FreeThreshold` | `30000` / `300000` | Phí ship cố định & ngưỡng miễn phí ship (VND) |
| `CatalogCache__Expiration` / `CatalogCache__MaxEntries` | `00:05:00` / `1000` | TTL và số entry tối đa của cache catalog |
| `SixLaborsLicenseKey` | Bắt buộc khi build `Release` / Docker | Khóa license `SixLabors.ImageSharp` 4.x |
| `RateLimiting__Enabled` | `true` | Bật/tắt toàn bộ rate limiting |
| `RateLimiting__AuthPermitLimit` / `GlobalPermitLimit` / `CouponValidatePermitLimit` | `5` / `100` / `10` | Giới hạn req/phút cho auth, toàn cục và coupon |
| `Cors__AllowedOrigins` | `http://localhost:3000` (Dev) | Origin được phép gọi API |
| `ForwardedHeaders__KnownProxies`, `KnownNetworks`, `ForwardLimit` | Loopback / `1` | Cấu hình proxy tin cậy đọc `X-Forwarded-For` |

</details>

---

## Cách chạy test

Integration test dùng **Testcontainers** để tự khởi chạy container `postgres:16` (yêu cầu Docker đang chạy).

```bash
# Chạy toàn bộ unit test + integration test
dotnet test backend/BookStore.slnx

# Chỉ chạy unit test (nhanh, không cần Docker — 706 tests)
dotnet test backend/tests/BookStore.UnitTests/BookStore.UnitTests.csproj

# Chỉ chạy integration test (cần Docker)
dotnet test backend/tests/BookStore.IntegrationTests/BookStore.IntegrationTests.csproj

# Kiểm tra code format
dotnet format --verify-no-changes
```

---

## Hạn chế đã biết & Hướng phát triển

- **Tìm kiếm tiếng Việt có dấu:** Tìm kiếm hiện phân biệt dấu (không phân biệt hoa thường); hướng phát triển là tích hợp extension `unaccent` của PostgreSQL.
- **Background worker nhiều instance:** `EmailOutboxWorker` và `ExpireOrdersWorker` hiện thiết kế cho mô hình single-instance; cần bổ sung distributed lock hoặc `SELECT ... FOR UPDATE SKIP LOCKED` khi scale ngang nhiều instance.
- **Thu hồi Access Token tức thì:** Khóa tài khoản thu hồi ngay mọi refresh token, nhưng access token JWT đã cấp vẫn còn hiệu lực tối đa 15 phút cho tới khi hết hạn.
- **Tích hợp frontend mẫu:** Bổ sung client web minh họa trọn vẹn luồng Checkout, VNPay Sandbox và quản trị.
