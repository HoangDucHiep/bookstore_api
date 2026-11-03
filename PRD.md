# PRD: BookStore API (ASP.NET Core)

> Phiên bản: 1.0 | Deadline: 5 ngày | Mục tiêu: portfolio project cho vị trí Intern Backend ASP.NET Core

---

## 1. Tổng quan

**BookStore API** là hệ thống backend REST cho cửa hàng sách online: khách xem/tìm sách, thêm giỏ hàng, áp coupon, đặt hàng, thanh toán qua **VNPay (sandbox)** hoặc COD, viết review, lưu wishlist, nhận email thông báo. Admin quản lý sách, ảnh, coupon, đơn hàng.

Chỉ làm **backend API** (không làm frontend). Swagger là giao diện demo chính.

### Mục tiêu
1. Có một project **hoàn chỉnh, chạy được, deploy được** để đưa vào CV.
2. Thể hiện kỹ năng backend thật: Clean Architecture, EF Core, JWT/refresh token, phân quyền, transaction và concurrency, tích hợp bên thứ ba (VNPay, email, lưu trữ ảnh), background job, test, Docker, CI.
3. Code đủ sạch để trả lời được mọi câu hỏi phỏng vấn kiểu "tại sao bạn làm vậy?".

### Không nằm trong phạm vi (Non-goals)
- Frontend, mobile app.
- Thanh toán thật (chỉ sandbox), hoàn tiền tự động qua VNPay.
- Tích hợp vận chuyển (GHN/GHTK), tính phí ship theo địa chỉ (dùng phí ship cố định cấu hình được).
- Microservices, message broker, Elasticsearch.
- Đa ngôn ngữ, đa tiền tệ (chỉ VND).

---

## 2. Vai trò người dùng

| Vai trò | Quyền |
|---|---|
| **Guest** | Xem/tìm sách, xem review, đăng ký, đăng nhập |
| **Customer** | Mọi quyền Guest + giỏ hàng, wishlist, đặt hàng, thanh toán, review, quản lý profile/địa chỉ |
| **Admin** | Mọi quyền Customer + CRUD sách/danh mục/tác giả/coupon, upload ảnh, quản lý đơn, kiểm duyệt review, xem thống kê |

---

## 3. Tech Stack (cố định, không tự đổi)

| Hạng mục | Lựa chọn |
|---|---|
| Runtime | .NET 10 (LTS), ASP.NET Core Web API (Controllers) |
| Database | PostgreSQL 16 (dev: Docker; prod: Neon free tier) |
| ORM | EF Core 10 + Npgsql, Migrations |
| Auth | JWT access token (15 phút) + refresh token (7 ngày, lưu hash trong DB, rotation) |
| Validation | FluentValidation |
| Logging | Serilog (console + file), request logging, correlation id |
| Email | `IEmailSender`: MailKit/SMTP (dev → Mailpit), Resend HTTP API (prod) + **Email Outbox** + BackgroundService |
| Lưu ảnh | `IFileStorage`: LocalFileStorage (dev), Cloudflare R2 (prod, API tương thích S3); xử lý ảnh bằng SixLabors.ImageSharp |
| Thanh toán | VNPay sandbox (HMAC SHA512), COD |
| Background jobs | `BackgroundService` / `IHostedService` (không dùng Hangfire cho gọn) |
| Cache | `IMemoryCache` cho danh mục, sách nổi bật |
| Rate limiting | Built-in `Microsoft.AspNetCore.RateLimiting` |
| API docs | Swashbuckle (Swagger UI, hỗ trợ nút Authorize Bearer) |
| Test | xUnit, NSubstitute, FluentAssertions, Testcontainers (PostgreSQL) cho integration test |
| DevOps | Dockerfile multi-stage, docker-compose (api, postgres, mailpit), GitHub Actions (build + test) |
| Deploy | Render / Railway / Fly.io (chọn 1) + Neon |

---

## 4. Kiến trúc

Clean Architecture đơn giản, 4 project + 2 test project:

```
BookStore.sln
src/
  BookStore.Domain/            # Entities, Enums, Domain exceptions (không phụ thuộc gì)
  BookStore.Application/       # Use cases (services), DTOs, Interfaces, Validators, Abstractions
  BookStore.Infrastructure/    # EF Core, Repositories, VNPay, Email, FileStorage, BackgroundServices
  BookStore.Api/               # Controllers, Middleware, Program.cs, DI, Swagger
tests/
  BookStore.UnitTests/
  BookStore.IntegrationTests/
```

Quy tắc phụ thuộc: `Api → Application, Infrastructure`; `Infrastructure → Application`; `Application → Domain`; `Domain → (none)`.

Không dùng MediatR/CQRS (giữ đơn giản, dùng Application Services theo từng feature).

---

## 5. Mô hình dữ liệu (Entities)

Tất cả entity kế thừa `BaseEntity` (`Id` Guid, `CreatedAt`, `UpdatedAt`). Dùng soft delete (`IsDeleted`) cho Book, Coupon.

**Identity & User**
- `User`: Email (unique), PasswordHash, FullName, Phone, AvatarUrl, Role (Customer/Admin), EmailConfirmed, IsActive
- `RefreshToken`: UserId, TokenHash, ExpiresAt, RevokedAt, ReplacedByTokenHash, CreatedByIp
- `EmailToken`: UserId, Type (ConfirmEmail/ResetPassword), TokenHash, ExpiresAt, UsedAt
- `Address`: UserId, ReceiverName, Phone, Province, District, Ward, Street, IsDefault

**Catalog**
- `Category`: Name, Slug (unique), ParentId (nullable, 1 cấp). Sách gán vào danh mục cha hoặc con đều được; lọc theo danh mục cha bao gồm sách của các danh mục con.
- `Author`: Name, Bio
- `Publisher`: Name
- `Book`: Title, Slug (unique), Isbn, Description, Price, DiscountPrice (nullable), Stock, PublishedYear, Pages, CategoryId, PublisherId, AverageRating, ReviewCount, SoldCount, IsActive, `RowVersion` (xmin concurrency token)
  - **Selling Price** = `DiscountPrice` nếu có, ngược lại `Price`. Validator bắt buộc `DiscountPrice < Price`. Giỏ hàng, coupon, checkout đều dùng Selling Price.
  - `IsActive = false` (**Discontinued**): vẫn hiển thị trong catalog nhưng không thêm vào giỏ/checkout được. `IsDeleted = true`: ẩn khỏi catalog công khai, đơn/review cũ vẫn tham chiếu được.
  - `SoldCount` tăng khi đơn chuyển sang `Completed` (không tăng lúc checkout nên không cần hoàn).
- `BookAuthor`: BookId, AuthorId (many-to-many)
- `BookImage`: BookId, Url, PublicId, IsPrimary, SortOrder

**Shopping**
- `Cart`: UserId (unique)
- `CartItem`: CartId, BookId, Quantity (unique BookId trong cart)
- `WishlistItem`: UserId, BookId (unique cặp)

**Coupon**
- `Coupon`: Code (unique, uppercase), Type (Percent/FixedAmount), Value, MaxDiscountAmount (nullable), MinOrderAmount, UsageLimit (nullable), UsedCount, PerUserLimit, StartsAt, ExpiresAt, IsActive
- `CouponUsage`: CouponId, UserId, OrderId, DiscountAmount, UsedAt

**Order & Payment**
- `Order`: OrderNumber (unique, vd `BK20261127-0001`), UserId, Status, PaymentMethod (VNPay/COD), PaymentStatus (Unpaid/Paid/Refunded), Subtotal, DiscountAmount, ShippingFee, Total, CouponId (nullable), Receiver snapshot (name, phone, full address), Note, ExpiresAt (cho Pending VNPay), PaidAt, CancelledAt, CancelReason
- `OrderItem`: OrderId, BookId, BookTitleSnapshot, UnitPrice, Quantity, LineTotal
- `PaymentTransaction`: OrderId, Provider, TxnRef (unique), ProviderTransactionNo, Amount, ResponseCode, TransactionStatus, BankCode, PayDate, RawData (jsonb), CreatedAt. Mỗi dòng là một **Payment Attempt**; một Order có thể có nhiều lần.
- `OrderNumberCounter`: Date (theo giờ Việt Nam, khóa chính), LastValue. Tăng bằng upsert nguyên tử trong transaction checkout để sinh `OrderNumber` = `BK{yyyyMMdd}-{NNNN}`.

**Review**
- `Review`: UserId, BookId, OrderId (đơn đã mua), Rating (1–5), Title, Content, Status (Visible/Hidden), unique (UserId, BookId)

**Email**
- `EmailOutbox`: ToEmail, Subject, Body (HTML), TemplateName, Status (Pending/Sent/Failed), RetryCount, LastError, ScheduledAt, SentAt

**Order status flow**
```
Pending ──(VNPay IPN thành công)──► Processing ──► Shipping ──► Completed
   │                                  │
   ├──(hết hạn 15 phút, VNPay)──► Expired
   └──(user/admin hủy)──────────► Cancelled
```
- VNPay: tạo order `Pending` + `Unpaid`; IPN thành công → `Processing` + `Paid`.
- VNPay IPN thất bại: đơn giữ `Pending` + `Unpaid`, chỉ ghi nhận trên `PaymentTransaction`; user được thanh toán lại tới `ExpiresAt`. `ExpiresAt` cố định từ lúc tạo đơn, không reset khi thanh toán lại.
- COD: tạo order `Processing` + `Unpaid` ngay (không có bước admin xác nhận); khi `Completed` → `Paid`.
- Chỉ được hủy khi `Pending` hoặc `Processing`. Hủy/Expired → hoàn tồn kho + hoàn lượt coupon.
  - **Customer** hủy được: đơn VNPay `Pending`, đơn COD `Processing`. Không hủy được đơn VNPay đã `Paid`.
  - **Admin** hủy được mọi đơn `Pending`/`Processing`; nếu đơn đã `Paid` thì đặt `PaymentStatus = Refunded` (hoàn tiền thủ công ngoài hệ thống).
- Ai được chuyển trạng thái nào: chỉ IPN chuyển `Pending → Processing`; chỉ job nền đặt `Expired`; admin chỉ chuyển `Processing → Shipping → Completed` (và hủy như trên). Đơn `Shipping` không hủy được.
- **Thanh toán đến muộn**: nếu IPN thành công đến khi đơn đã `Expired`, đơn giữ `Expired`, đặt `PaymentStatus = Paid`, lưu giao dịch và log cảnh báo cần hoàn tiền thủ công (xem `docs/adr/0001`).

---

## 6. Yêu cầu chức năng

Ưu tiên: **P0** = bắt buộc, **P1** = nên có, **P2** = có thời gian thì làm. Nếu trễ lịch, cắt từ P2 trở lên.

### 6.1 Auth & Profile
| ID | Ưu tiên | Yêu cầu |
|---|---|---|
| AUTH-1 | P0 | Đăng ký (email, password mạnh, họ tên). Gửi email xác nhận tài khoản |
| AUTH-2 | P0 | Đăng nhập trả access + refresh token; từ chối nếu chưa xác nhận email hoặc bị khóa |
| AUTH-3 | P0 | Refresh token có **rotation**; dùng lại token cũ đã bị thay → thu hồi **toàn bộ** refresh token của user (xem `docs/adr/0002`) |
| AUTH-4 | P0 | Logout (thu hồi refresh token) |
| AUTH-5 | P1 | Quên mật khẩu → email chứa link/token (hết hạn 30 phút, dùng 1 lần) → đặt lại mật khẩu |
| AUTH-6 | P1 | Đổi mật khẩu |
| AUTH-7 | P0 | Gửi lại email xác nhận; rate limit như auth, luôn trả cùng một thông điệp dù email có tồn tại hay không. Token xác nhận hết hạn sau 24 giờ |
| USER-1 | P0 | Xem/sửa profile, upload avatar |
| USER-2 | P0 | CRUD địa chỉ giao hàng, đặt địa chỉ mặc định |
| ADMIN-1 | P2 | Admin khóa/mở khóa user, xem danh sách user |

Hash mật khẩu bằng `PasswordHasher<T>` hoặc BCrypt. Seed 1 tài khoản Admin từ biến môi trường.

### 6.2 Catalog
| ID | Ưu tiên | Yêu cầu |
|---|---|---|
| CAT-1 | P0 | Admin CRUD Category, Author, Publisher |
| BOOK-1 | P0 | Admin CRUD Book (soft delete), gán nhiều tác giả |
| BOOK-2 | P0 | Public: danh sách sách với **tìm kiếm** (title/author/ISBN), **lọc** (category, author, publisher, khoảng giá, còn hàng, rating tối thiểu), **sắp xếp** (mới nhất, giá, bán chạy, rating), **phân trang** |
| BOOK-3 | P0 | Public: chi tiết sách theo id/slug (kèm ảnh, tác giả, rating trung bình) |
| BOOK-4 | P1 | Sách liên quan (cùng category), sách bán chạy, sách mới |
| BOOK-5 | P1 | Cache danh mục và danh sách sách nổi bật bằng MemoryCache, invalidate khi admin cập nhật |

### 6.3 Upload ảnh
| ID | Ưu tiên | Yêu cầu |
|---|---|---|
| IMG-1 | P0 | Admin upload nhiều ảnh cho sách (tối đa 6 ảnh/sách), đặt ảnh chính, sắp xếp, xóa |
| IMG-2 | P0 | User upload avatar |
| IMG-3 | P0 | Validate: chỉ jpg/png/webp, tối đa 5 MB, kiểm tra **magic bytes** (không tin Content-Type/extension), tên file được sinh lại (GUID) |
| IMG-4 | P1 | Dùng ImageSharp: resize về tối đa 1200px cạnh dài, tạo thumbnail 300px, chuyển webp |
| IMG-5 | P0 | Trừu tượng hóa qua `IFileStorage` (Local cho dev, Cloudflare R2 cho prod); xóa ảnh trên storage khi xóa record |

### 6.4 Giỏ hàng & Wishlist
| ID | Ưu tiên | Yêu cầu |
|---|---|---|
| CART-1 | P0 | Xem giỏ, thêm, sửa số lượng, xóa item, xóa giỏ |
| CART-2 | P0 | Không cho thêm quá tồn kho; sách ngừng bán bị đánh dấu không hợp lệ khi xem giỏ. Giỏ **không giữ chỗ** tồn kho: chỉ kiểm tra khi thêm/sửa; khi xem giỏ, item vượt tồn kho hiện tại cũng bị đánh dấu không hợp lệ |
| CART-3 | P0 | Trả về tổng tạm tính, và preview giảm giá nếu truyền mã coupon |
| WISH-1 | P0 | Thêm/xóa/xem wishlist (phân trang), idempotent khi thêm trùng |
| WISH-2 | P1 | Chuyển item từ wishlist sang giỏ hàng |
| WISH-3 | P2 | Gửi email khi sách trong wishlist giảm giá (nếu kịp) |

### 6.5 Coupon
| ID | Ưu tiên | Yêu cầu |
|---|---|---|
| COUP-1 | P0 | Admin CRUD coupon |
| COUP-2 | P0 | Endpoint validate coupon: trả giảm giá dự kiến hoặc lý do lỗi rõ ràng |
| COUP-3 | P0 | Điều kiện hợp lệ: đang active, trong thời gian hiệu lực, chưa hết `UsageLimit`, user chưa vượt `PerUserLimit`, subtotal ≥ `MinOrderAmount` |
| COUP-4 | P0 | Tính giảm: `Percent` = subtotal × value%, **làm tròn xuống** tới đồng, bị chặn bởi `MaxDiscountAmount`; `FixedAmount` = value; giảm không vượt quá subtotal |
| COUP-5 | P0 | Tăng `UsedCount` **nguyên tử** (không vượt limit khi đặt song song); hủy/hết hạn đơn thì hoàn lượt: xóa `CouponUsage` và giảm `UsedCount` nguyên tử (không xuống dưới 0) |

Coupon chỉ áp lên subtotal (không áp lên phí ship). Mỗi đơn tối đa 1 coupon.

### 6.6 Đặt hàng & Thanh toán
| ID | Ưu tiên | Yêu cầu |
|---|---|---|
| ORD-1 | P0 | Checkout từ giỏ: chọn địa chỉ, phương thức thanh toán, coupon (tùy chọn), ghi chú |
| ORD-2 | P0 | Trong **một transaction**: kiểm tra sách, trừ tồn kho nguyên tử, ghi coupon usage, tạo Order + OrderItem (snapshot giá, tên), xóa giỏ |
| ORD-3 | P0 | Trừ tồn kho an toàn khi mua song song: thực hiện trừ kho bằng một câu lệnh cập nhật nguyên tử có điều kiện còn đủ hàng (không đọc rồi ghi); nếu không có dòng nào bị cập nhật thì báo hết hàng |
| ORD-3a | P0 | Giỏ có item không hợp lệ (ngừng bán, đã xóa, vượt tồn kho) → từ chối **toàn bộ** checkout (409) kèm danh sách item lỗi, giỏ giữ nguyên |
| ORD-3b | P0 | Coupon được kiểm tra lại đầy đủ khi checkout; nếu không còn hợp lệ → từ chối checkout, không âm thầm bỏ coupon |
| ORD-3c | P0 | `OrderNumber` = `BK{yyyyMMdd theo giờ VN}-{NNNN}`, số thứ tự theo ngày sinh từ `OrderNumberCounter` bằng upsert nguyên tử trong transaction checkout |
| ORD-4 | P0 | User xem lịch sử đơn (phân trang, lọc trạng thái), chi tiết đơn |
| ORD-5 | P0 | User hủy đơn khi còn được phép; hoàn tồn kho + coupon |
| ORD-6 | P0 | Admin xem tất cả đơn (lọc, tìm theo mã), cập nhật trạng thái theo đúng state machine (không cho nhảy trạng thái sai) |
| ORD-7 | P0 | Background job mỗi 1 phút: hủy đơn VNPay `Pending` quá `ExpiresAt` (15 phút) → `Expired`, hoàn tồn kho + coupon |
| PAY-1 | P0 | `POST /api/payments/vnpay/create` → trả `paymentUrl` (chỉ cho order của chính user, trạng thái Pending, chưa hết hạn). `vnp_ExpireDate` = `Order.ExpiresAt` |
| PAY-2 | P0 | `GET /api/payments/vnpay/return` → verify chữ ký, trả kết quả hiển thị (không đổi trạng thái đơn tại đây) |
| PAY-3 | P0 | `GET /api/payments/vnpay/ipn` → nguồn sự thật. Thứ tự: verify chữ ký → tìm order theo `vnp_TxnRef` → kiểm tra số tiền (×100) → kiểm tra chưa xử lý (idempotent) → cập nhật Order + PaymentTransaction trong transaction → trả đúng `RspCode`/`Message` theo tài liệu VNPay |
| PAY-4 | P0 | Lưu mọi callback (RawData) vào `PaymentTransaction` để debug |
| PAY-5 | P1 | COD: xác nhận thanh toán khi admin chuyển đơn sang `Completed` |
| PAY-6 | P1 | `vnp_TxnRef` không dùng trực tiếp OrderId; dùng chuỗi duy nhất (OrderNumber + timestamp) để cho phép thanh toán lại |

Phí ship: cố định từ cấu hình (`Shipping:Fee`), miễn phí nếu subtotal sau giảm ≥ `Shipping:FreeThreshold`.

### 6.7 Review
| ID | Ưu tiên | Yêu cầu |
|---|---|---|
| REV-1 | P0 | Customer chỉ review sách đã mua và đơn ở trạng thái `Completed` (verified purchase) |
| REV-2 | P0 | Mỗi user chỉ 1 review/sách; được sửa/xóa review của mình |
| REV-3 | P0 | Rating 1–5, nội dung tối đa 2000 ký tự |
| REV-4 | P0 | Cập nhật `AverageRating` và `ReviewCount` của Book mỗi khi thêm/sửa/xóa/ẩn review (trong cùng transaction) |
| REV-5 | P0 | Public: danh sách review theo sách (phân trang, sắp xếp mới nhất/rating) + phân bố số sao |
| REV-6 | P1 | Admin ẩn/hiện review vi phạm |

- Review bị ẩn **không** tính vào `AverageRating`/`ReviewCount`; tác giả không sửa được review đang bị ẩn.
- `Review.OrderId` = đơn `Completed` gần nhất chứa sách đó.
- Xóa review là xóa cứng; sau khi xóa, user được viết review mới.

### 6.8 Email
| ID | Ưu tiên | Yêu cầu |
|---|---|---|
| MAIL-1 | P0 | Dùng **Outbox pattern**: ghi `EmailOutbox` trong cùng transaction với nghiệp vụ; `BackgroundService` gửi, retry tối đa 5 lần với backoff, ghi `LastError` |
| MAIL-2 | P0 | Template HTML (đơn giản, có placeholder): xác nhận tài khoản, quên mật khẩu, đặt hàng thành công, thanh toán thành công, đơn bị hủy/hết hạn |
| MAIL-3 | P0 | `IEmailSender` có 2 implement: SMTP (MailKit, dev với Mailpit) và Resend HTTP API (prod). Chọn bằng cấu hình |
| MAIL-4 | P2 | Admin xem danh sách outbox (trạng thái, lỗi) |

Lưu ý deploy: nhiều nền tảng free tier **chặn cổng SMTP gửi ra**, vì vậy prod dùng HTTP API.

### 6.9 Admin Dashboard (P1)
- `GET /api/admin/stats/overview`: tổng doanh thu, số đơn theo trạng thái, số user, sách sắp hết hàng.
- `GET /api/admin/stats/revenue?from=&to=&groupBy=day|month`: doanh thu theo ngày/tháng (LINQ GroupBy).
- `GET /api/admin/stats/top-books`: top sách bán chạy.

**Doanh thu** = tổng `Total` của các đơn có `PaymentStatus = Paid` và trạng thái khác `Expired` (loại đơn `Refunded` và thanh toán đến muộn). Nhóm theo `PaidAt` quy đổi giờ Việt Nam.

---

## 7. Danh sách API (tóm tắt)

Base path: `/api/v1`. Tất cả response lỗi theo chuẩn **ProblemDetails (RFC 7807)**.

**Auth**: `POST /auth/register`, `POST /auth/confirm-email`, `POST /auth/resend-confirmation`, `POST /auth/login`, `POST /auth/refresh`, `POST /auth/logout`, `POST /auth/forgot-password`, `POST /auth/reset-password`, `POST /auth/change-password`

**Profile**: `GET/PUT /me`, `POST /me/avatar`, `GET/POST/PUT/DELETE /me/addresses`

**Catalog (public)**: `GET /books`, `GET /books/{idOrSlug}`, `GET /books/{id}/related`, `GET /categories`, `GET /authors`, `GET /publishers`

**Catalog (admin)**: `POST/PUT/DELETE /admin/books`, `POST /admin/books/{id}/images`, `PUT /admin/books/{id}/images/{imageId}/primary`, `DELETE /admin/books/{id}/images/{imageId}`, CRUD `/admin/categories|authors|publishers`

**Cart**: `GET /cart`, `POST /cart/items`, `PUT /cart/items/{bookId}`, `DELETE /cart/items/{bookId}`, `DELETE /cart`

**Wishlist**: `GET /wishlist`, `POST /wishlist/{bookId}`, `DELETE /wishlist/{bookId}`, `POST /wishlist/{bookId}/move-to-cart`

**Coupon**: `POST /coupons/validate`, CRUD `/admin/coupons`

**Orders**: `POST /orders` (checkout), `GET /orders`, `GET /orders/{id}`, `POST /orders/{id}/cancel`, `GET /admin/orders`, `PUT /admin/orders/{id}/status`

**Payments**: `POST /payments/vnpay/create`, `GET /payments/vnpay/return`, `GET /payments/vnpay/ipn`

**Reviews**: `GET /books/{id}/reviews`, `POST /books/{id}/reviews`, `PUT /reviews/{id}`, `DELETE /reviews/{id}`, `PUT /admin/reviews/{id}/visibility`

**Admin stats**: `GET /admin/stats/overview|revenue|top-books`

**Health**: `GET /health` (kiểm tra DB)

---

## 8. Yêu cầu phi chức năng

- **Bảo mật**: không commit secret; dùng User Secrets/biến môi trường; password hash; refresh token lưu hash; authorization theo resource (user chỉ truy cập dữ liệu của mình, trả 404 thay vì 403 để tránh lộ tồn tại); chặn mass assignment bằng DTO; CORS cấu hình theo môi trường; security headers cơ bản.
- **Rate limiting**: login/register/forgot-password giới hạn chặt (vd 5 request/phút/IP); API chung nới hơn.
- **Hiệu năng**: mọi list endpoint có phân trang (mặc định 20, tối đa 100); dùng `AsNoTracking` cho query đọc; tránh N+1 (dùng `Include`/projection); index cho cột tìm kiếm/lọc (Slug, Email, OrderNumber, TxnRef, FK).
- **Độ tin cậy**: global exception middleware; transaction cho mọi nghiệp vụ đa bảng; IPN idempotent; job nền không làm sập app khi lỗi.
- **Quan sát**: Serilog structured log, correlation id, log mọi callback VNPay (che dữ liệu nhạy cảm).
- **Chất lượng**: unit test cho nghiệp vụ lõi, integration test cho luồng chính, CI xanh.
- **Tiền tệ**: dùng `decimal`, cột `numeric(18,0)`; làm tròn rõ ràng.
- **Thời gian**: lưu UTC, trả ISO 8601.

---

## 9. Kế hoạch 5 ngày

| Ngày | Mục tiêu | Kết quả cần có cuối ngày |
|---|---|---|
| **1** | Nền tảng + Auth + Catalog | Solution, Docker compose, DbContext, migration, JWT + refresh, email xác nhận (Outbox + Mailpit), CRUD Category/Author/Publisher/Book, tìm kiếm/lọc/phân trang. **Đăng ký VNPay sandbox + Resend + Cloudflare R2 ngay đầu ngày.** |
| **2** | Ảnh + Cart + Wishlist + Coupon | Upload ảnh (local + Cloudflare R2 + ImageSharp), Cart, Wishlist, Coupon (validate, tính giảm), Address/Profile |
| **3** | Order + VNPay | Checkout transaction, trừ kho nguyên tử, coupon usage, VNPay create/return/IPN, job hủy đơn hết hạn, email đơn hàng, COD |
| **4** | Review + Admin + Hardening | Review (verified purchase, rating aggregate), admin order/review/stats, global exception, rate limit, validation đầy đủ, unit + integration test |
| **5** | Deploy + Tài liệu | Dockerfile, GitHub Actions, deploy live, test full flow VNPay trên môi trường live, README (ERD, sơ đồ luồng thanh toán, hướng dẫn chạy, ảnh Swagger), seed data demo, quay video demo 2–3 phút |

**Quy tắc cắt phạm vi**: nếu cuối ngày 3 chưa xong VNPay IPN, ngừng thêm tính năng mới, dành ngày 4 để làm xong P0 trước. Không làm P2 trước khi toàn bộ P0 và P1 xong và deploy được.

**Deploy sớm**: nên deploy bản đầu tiên (chỉ health + auth) ngay cuối ngày 1 hoặc đầu ngày 2 để phát hiện sớm lỗi hạ tầng và có URL public cho IPN.

---

## 10. Definition of Done

Project coi là hoàn thành khi:

- [ ] Toàn bộ P0 chạy đúng, P1 làm được càng nhiều càng tốt.
- [ ] Deploy live, có URL Swagger public, `/health` trả OK.
- [ ] Chạy trọn luồng trên môi trường live: đăng ký → xác nhận email → đăng nhập → thêm giỏ → áp coupon → checkout → thanh toán VNPay sandbox → IPN cập nhật `Paid` → nhận email → review sau khi đơn `Completed`.
- [ ] Mua song song khi tồn kho còn ít không bị âm kho (có integration test chứng minh).
- [ ] IPN gọi lặp lại không xử lý hai lần (có test).
- [ ] Đơn VNPay quá 15 phút tự `Expired`, hoàn kho và coupon.
- [ ] `dotnet build` và `dotnet test` pass; CI GitHub Actions xanh.
- [ ] `docker compose up` chạy được toàn bộ hệ thống từ máy sạch.
- [ ] README có: mô tả, tech stack, ERD, sơ đồ luồng VNPay, hướng dẫn chạy, biến môi trường mẫu (`.env.example`), tài khoản demo, link live, danh sách tính năng.
- [ ] Không có secret nào trong git history.
- [ ] Seed data demo (30+ sách, vài coupon, 1 admin, 1 customer) để người xem thử ngay.

---

## 11. Rủi ro & cách giảm thiểu

| Rủi ro | Giảm thiểu |
|---|---|
| Sai chữ ký VNPay | Viết `VnPayLibrary` riêng và unit test với dữ liệu mẫu trong tài liệu VNPay; sắp xếp tham số theo alphabet; URL-encode đúng chuẩn |
| IPN không gọi được local | Deploy sớm hoặc dùng ngrok/cloudflared; cấu hình IPN URL trong trang sandbox |
| Free tier chặn SMTP | Dùng Resend HTTP API cho prod |
| Free tier mất file local | Dùng Cloudflare R2 cho prod |
| Free tier "ngủ" (cold start) | Ghi chú trong README; giữ job nền chịu được restart |
| Trễ lịch | Cắt P2, rồi P1 theo thứ tự ngược; luôn giữ bản chạy được trên nhánh `main` |
| Agent sinh code sai/không hiểu | Làm theo từng milestone nhỏ, tự đọc và hiểu từng phần, chạy test sau mỗi bước |

---

## 12. Cấu hình (biến môi trường)

```
ConnectionStrings__Default=
Jwt__Issuer= / Jwt__Audience= / Jwt__Secret= (>= 32 ký tự)
Jwt__AccessTokenMinutes=15 / Jwt__RefreshTokenDays=7
Admin__Email= / Admin__Password=          # seed admin
Email__Provider=Smtp|Resend
Email__From=
Smtp__Host= / Smtp__Port=
Resend__ApiKey=
Storage__Provider=Local|R2
R2__AccountId= / R2__AccessKeyId= / R2__SecretAccessKey= / R2__BucketName= / R2__PublicBaseUrl=
VnPay__TmnCode= / VnPay__HashSecret= / VnPay__BaseUrl= / VnPay__ReturnUrl= / VnPay__IpnUrl=
Order__PendingExpiryMinutes=15
Shipping__Fee=30000 / Shipping__FreeThreshold=300000
App__PublicBaseUrl=                        # dùng tạo link trong email
```
