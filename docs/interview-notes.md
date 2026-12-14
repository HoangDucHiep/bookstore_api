# Ghi chú ôn phỏng vấn: các quyết định thiết kế

Tài liệu này giải thích các quyết định khó nhất trong BookStore API: làm gì, vì sao, nằm ở file nào, và câu hỏi phỏng vấn có thể gặp. Mọi đường dẫn tính từ gốc repo.

## 1. Trừ kho nguyên tử khi checkout

**Quyết định.** Checkout chạy trong một transaction. Mỗi sách được trừ kho bằng một câu `UPDATE` có điều kiện:

```sql
UPDATE "Books" SET "Stock" = "Stock" - @qty, "UpdatedAt" = @now
WHERE "Id" = @id AND NOT "IsDeleted" AND NOT "IsDiscontinued" AND "Stock" >= @qty
RETURNING "Title", "Price", "DiscountPrice"
```

Không có dòng nào bị cập nhật nghĩa là hết hàng: ném lỗi 409 và transaction rollback toàn bộ (kho đã trừ của sách trước, lượt coupon, đơn, giỏ, email).

**Vì sao.** Cách "đọc tồn kho, kiểm tra, rồi ghi" có race condition: hai request cùng đọc `Stock = 1`, cùng thấy đủ, cùng ghi `0`, bán hai cuốn cho một cuốn. Câu `UPDATE ... WHERE Stock >= qty` để PostgreSQL khóa dòng và kiểm tra điều kiện trong cùng một bước, nên request thứ hai chờ, rồi thấy `Stock = 0` và không cập nhật được gì. `RETURNING` lấy giá và tên đúng từ dòng vừa trừ, nên snapshot trong `OrderItem` không lệch với lần trừ kho, và server không bao giờ tin giá client gửi.

**Chi tiết đáng nói.**
- Trước khi trừ kho, giỏ bị khóa (`SELECT ... FOR UPDATE` trên `Carts`). Hai checkout song song của cùng user vì vậy chạy tuần tự, và request sau thấy giỏ rỗng.
- Các sách được trừ theo `BookId` tăng dần. Mọi transaction khóa sách theo cùng một thứ tự nên không deadlock.
- Bước kiểm tra trước (`EnsureAllItemsValidAsync`) chỉ để báo đủ danh sách item lỗi cho khách. Chốt chặn thật là câu `UPDATE`.

**File.** `backend/src/BookStore.Application/Orders/CheckoutService.cs` (`CheckoutAsync`, `DeductStockAsync`).

**Test chứng minh.** `backend/tests/BookStore.IntegrationTests/Orders/CheckoutConcurrencyTests.cs`: `Checkout_TwoUsersBuyLastCopyInParallel_ExactlyOneSucceedsAndStockIsZero`, `Checkout_TenBuyersForThreeCopies_ExactlyThreeSucceed`.

**Câu hỏi dự kiến.**
- *Sao không dùng optimistic concurrency (RowVersion) cho kho?* Có thể, nhưng request thua phải retry. Với `UPDATE` có điều kiện, request thua biết ngay là hết hàng, không cần vòng lặp retry. `xmin` vẫn được dùng để chặn admin ghi đè sách bằng bản cũ.
- *Sao không dùng `SERIALIZABLE`?* Nặng hơn và cũng bắt phải retry khi lỗi tuần tự hóa. Khóa dòng ở đúng chỗ cần là đủ.
- *Giỏ có giữ chỗ kho không?* Không (PRD CART-2). Kho chỉ bị trừ lúc checkout.

## 2. Coupon nguyên tử và hoàn lượt

**Quyết định.**
- Khi checkout: khóa dòng coupon (`FOR UPDATE`), đánh giá điều kiện bằng `CouponEvaluator` (active, thời hạn, `MinOrderAmount`, `PerUserLimit` đếm qua `CouponUsage`), rồi tăng `UsedCount` bằng `UPDATE ... WHERE UsageLimit IS NULL OR UsedCount < UsageLimit`. Không có dòng nào được cập nhật nghĩa là hết lượt.
- Khi hủy hoặc hết hạn: xóa `CouponUsage` của đơn trước. Chỉ khi thật sự xóa được một dòng thì mới giảm `UsedCount` với điều kiện `UsedCount > 0`.

**Vì sao.** Tăng bằng một câu lệnh có điều kiện nên không bao giờ vượt `UsageLimit`, kể cả khi đặt song song. Hoàn lượt dựa vào việc xóa `CouponUsage`, nên chạy lặp (job chạy lại, hủy song song) cũng không giảm hai lần. `UsedCount` cũng không bao giờ âm.

**File.** `CheckoutService.ApplyCouponAsync`; `backend/src/BookStore.Application/Orders/OrderCompensationService.cs` (`ReleaseCouponAsync`, `RestoreStockAsync`); `backend/src/BookStore.Domain/Coupons/DiscountCalculator.cs`.

**Câu hỏi dự kiến.**
- *Đã khóa dòng coupon rồi sao còn cần `UPDATE` có điều kiện?* Đó là chốt chặn cuối theo quy tắc dự án. Nếu sau này có đường ghi khác quên khóa, điều kiện trong `UPDATE` vẫn giữ đúng giới hạn.
- *Giảm giá phần trăm làm tròn thế nào?* Làm tròn xuống tới đồng, chặn bởi `MaxDiscountAmount`, và không vượt subtotal (PRD COUP-4).

## 3. VNPay IPN: idempotent và khóa đơn trước

**Quyết định.** ReturnUrl chỉ để hiển thị. Chỉ IPN được đổi trạng thái đơn. Thứ tự xử lý:

1. Verify chữ ký HMAC SHA512. Sai thì trả `97`.
2. Tìm giao dịch theo `vnp_TxnRef`. Không có thì trả `01`.
3. Khóa dòng `Order` (`SELECT ... FOR UPDATE`), rồi mới đọc `PaymentTransaction`.
4. So số tiền: `vnp_Amount / 100 == Order.Total`. Sai thì lưu `RawData` và trả `04`.
5. Giao dịch không còn `Pending` thì trả `02` (đã xác nhận).
6. Thành công thì `Order.MarkPaid` (`Pending` sang `Processing` + `Paid`) và ghi email vào outbox. Thất bại thì chỉ ghi trên giao dịch, đơn giữ `Pending` để khách trả lại tới `ExpiresAt`.
7. Commit, rồi trả `00`. Lỗi không lường trước trả `99` để VNPay gọi lại.

**Vì sao khóa Order trước.** Order là thứ mà IPN, khách hủy, admin hủy và job hết hạn cùng ghi. Mọi nơi ghi Order đều khóa Order trước (qua `OrderLocking`), rồi mới tới Books, Coupon, bộ đếm. Cùng một thứ tự khóa thì không deadlock. Hai IPN lặp cùng `TxnRef` sẽ xếp hàng ở bước 3. IPN sau thấy giao dịch đã `Succeeded` và trả `02`, nên không xử lý hai lần.

**Thanh toán đến muộn** (ADR 0001). IPN thành công đến khi đơn đã `Expired` hoặc `Cancelled` thì đơn giữ nguyên trạng thái, đặt `PaymentStatus = Paid`, không đụng lại kho và coupon (đã hoàn một lần), và log cảnh báo để hoàn tiền thủ công.

**`vnp_TxnRef`.** Bằng mã đơn (chỉ chữ số) + thời điểm theo giờ Việt Nam + phần hex ngẫu nhiên, nên mỗi lần bấm thanh toán là một Payment Attempt riêng. Unique index trên `TxnRef` là chốt chặn cuối.

**File.** `backend/src/BookStore.Application/Payments/VnPayIpnService.cs`, `VnPayIpnResult.cs`, `TxnRefGenerator.cs`; `backend/src/BookStore.Infrastructure/VnPay/VnPayLibrary.cs`; `backend/src/BookStore.Application/Orders/OrderLocking.cs`; `docs/adr/0001-late-vnpay-payment-on-expired-order.md`.

**Test chứng minh.** `backend/tests/BookStore.IntegrationTests/Payments/VnPayIpnTests.cs` (`Ipn_RepeatedForSameTxnRef_ProcessesExactlyOnce`, `Ipn_SuccessAfterCustomerCancelled_KeepsCancelledMarksPaidAndDoesNotRestoreStockTwice`); unit test chữ ký trong `backend/tests/BookStore.UnitTests/Payments/VnPayLibrary*Tests.cs`.

**Câu hỏi dự kiến.**
- *Sao không đổi trạng thái ở ReturnUrl?* ReturnUrl đi qua trình duyệt của khách, có thể bị sửa hoặc không bao giờ tới (khách tắt tab). IPN là server-to-server, có chữ ký.
- *Ký thế nào?* Sắp tham số `vnp_*` theo tên (ordinal), URL-encode theo chuẩn VNPay, HMAC SHA512 với `HashSecret`. Khi verify thì bỏ `vnp_SecureHash` và `vnp_SecureHashType`.
- *Vì sao trả `99` khi lỗi lạ?* Để VNPay gọi lại. Lỗi tạm thời (mất kết nối DB, deadlock) sẽ tự lành vì xử lý đã idempotent.

## 4. Refresh token có rotation và phát hiện dùng lại

**Quyết định.**
- Access token JWT sống 15 phút. Refresh token sống 7 ngày, ngẫu nhiên an toàn, DB chỉ lưu SHA-256.
- Mỗi lần refresh, token cũ bị đánh dấu đã thay (`ReplacedByTokenHash`) và client nhận token mới.
- Một token đã bị thay mà được gửi lại là dấu hiệu bị đánh cắp: thu hồi **toàn bộ** refresh token của user bằng một câu `UPDATE` (ADR 0002).
- Hai refresh song song cùng một token: request thua gặp lỗi concurrency khi lưu và cũng bị coi là dùng lại.

**Vì sao.** Lưu hash thì lộ DB cũng không dùng được token. Rotation giúp phát hiện token bị đánh cắp: kẻ trộm và người dùng thật sẽ có một bên dùng lại token cũ. Thu hồi toàn bộ đơn giản hơn lần theo chuỗi token và không để kẻ tấn công giữ phiên nào.

**File.** `backend/src/BookStore.Application/Auth/SessionService.cs`, `RefreshTokenRevoker.cs`; `backend/src/BookStore.Infrastructure/Auth/JwtTokenService.cs`; `docs/adr/0002-refresh-token-reuse-revokes-all-tokens.md`.

**Test chứng minh.** `backend/tests/BookStore.IntegrationTests/Auth/LoginAndRefreshTests.cs` (`Refresh_OldTokenReused_RevokesAllTokensOfUser`, `Reuse_DoesNotAffectOtherUsers`).

**Câu hỏi dự kiến.**
- *Logout có vô hiệu access token không?* Không, access token là JWT không trạng thái nên sống tới khi hết 15 phút. Đó là lý do để thời hạn ngắn.
- *Đăng nhập sai có tiết lộ email tồn tại không?* Không. Thông báo chung chung, và email không tồn tại vẫn chạy một lần verify hash giả để thời gian phản hồi giống nhau.

## 5. Email qua Outbox

**Quyết định.** Service nghiệp vụ không gửi email. Chúng chỉ thêm một dòng `EmailOutbox` vào cùng `SaveChanges` và transaction với nghiệp vụ (ví dụ đặt hàng). `EmailOutboxWorker` (BackgroundService) định kỳ lấy các email `Pending` đã đến hạn và gửi. Gửi lỗi thì tăng `RetryCount` và hẹn lại sau 2, 4, 8, 16 phút. Tới lần thứ 5 thì chuyển `Failed` và ghi `LastError`.

**Vì sao.** Nếu gửi email ngay trong request: SMTP chậm làm request chậm, và gửi xong mà transaction rollback thì khách nhận email cho một đơn không tồn tại. Outbox bảo đảm email tồn tại khi và chỉ khi nghiệp vụ đã commit.

**Giới hạn thật.** Gửi kiểu at-least-once: app chết giữa lúc gửi và lúc lưu `Sent` thì email có thể bị gửi lại. Worker chưa có khóa giữa nhiều instance, nên chạy nhiều instance có thể gửi trùng.

**File.** `backend/src/BookStore.Infrastructure/Email/EmailOutboxService.cs`, `EmailOutboxProcessor.cs`, `EmailOutboxWorker.cs`; `backend/src/BookStore.Domain/Email/EmailOutbox.cs` (`RegisterFailure`).

**Câu hỏi dự kiến.**
- *Sao không dùng message broker?* PRD loại broker khỏi phạm vi. Bảng outbox + BackgroundService đủ cho một instance.
- *Chạy nhiều instance thì sao?* Cần khóa dòng khi lấy lô, ví dụ `SELECT ... FOR UPDATE SKIP LOCKED`, để mỗi email chỉ một instance lấy.

## 6. Job hết hạn đơn VNPay

**Quyết định.** `ExpireOrdersWorker` chạy ngay khi khởi động, sau đó mỗi phút một lần. Mỗi lượt chọn theo lô các đơn VNPay `Pending` + `Unpaid` có `ExpiresAt <= now`. Mỗi đơn được xử lý trong scope và transaction riêng: khóa Order, kiểm tra lại `IsDueForExpiry`, chuyển `Expired`, hoàn kho, hoàn coupon, ghi email.

**Vì sao.**
- Mỗi đơn một transaction nên một đơn lỗi không kéo theo các đơn khác.
- Kiểm tra lại sau khi khóa vì IPN có thể vừa thanh toán đơn đó. Nhờ vậy job idempotent.
- Exception chỉ được log, không bao giờ làm sập app.
- Dùng `IServiceScopeFactory` vì DbContext là scoped, còn BackgroundService là singleton.

**File.** `backend/src/BookStore.Infrastructure/BackgroundServices/ExpireOrdersWorker.cs`; `backend/src/BookStore.Application/Orders/OrderExpirationService.cs`, `OrderExpirer.cs`.

**Câu hỏi dự kiến.**
- *App tắt 1 giờ rồi bật lại thì sao?* Lượt chạy ngay khi khởi động sẽ dọn mọi đơn đã quá hạn.
- *Một đơn lỗi mãi có làm vòng lặp quay vô hạn không?* Không. Đơn đã thử trong lượt bị loại khỏi các lô sau của lượt đó và được thử lại ở lượt kế.

## 7. Upload ảnh an toàn

**Quyết định.**
- Đọc tối đa 5 MB + 1 byte. Vượt thì từ chối sớm, không nạp cả file vào bộ nhớ.
- Kiểm tra magic bytes của JPEG (`FF D8 FF`), PNG (`89 50 4E 47 0D 0A 1A 0A`), WebP (`RIFF....WEBP`), không tin đuôi file hay Content-Type.
- Decode bằng ImageSharp; decode lỗi thì từ chối. Resize cạnh dài tối đa 1200px, tạo thumbnail 300px, lưu WebP với tên GUID.
- Mọi thao tác lưu file đi qua `IFileStorage` (Local khi dev, Cloudflare R2 khi prod).

**Vì sao.** Đuôi file và Content-Type do client tự đặt. Magic bytes cộng với decode thật mới chứng minh đó là ảnh. Encode lại thành WebP còn loại bỏ dữ liệu lạ nhúng trong file gốc. Tên GUID chặn path traversal và ghi đè file.

**File.** `backend/src/BookStore.Application/Catalog/Books/Images/ImageUploadRules.cs`; `backend/src/BookStore.Infrastructure/Storage/ImageSharpProcessor.cs`, `LocalFileStorage.cs`, `R2FileStorage.cs`.

**Câu hỏi dự kiến.**
- *Sao giới hạn số ảnh xử lý cùng lúc?* Decode ảnh lớn tốn RAM và CPU. `ImageSharpProcessor` chỉ cho vài ảnh xử lý song song, các request còn lại chờ lượt.
- *Xóa ảnh mà xóa file trên storage lỗi thì sao?* Xóa file là best-effort: lỗi chỉ được log, record ảnh vẫn bị xóa.
