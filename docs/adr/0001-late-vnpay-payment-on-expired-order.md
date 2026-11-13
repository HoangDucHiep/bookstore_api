# Thanh toán VNPay đến muộn không hồi sinh đơn đã hết hạn

Đơn VNPay `Pending` tự `Expired` sau 15 phút và đã hoàn tồn kho + coupon. Để ngăn trả tiền sau hạn, `vnp_ExpireDate` được đặt bằng `Order.ExpiresAt`; nhưng nếu một IPN thành công vẫn đến sau khi đơn đã `Expired` (lệch giờ, IPN gửi lại), ta **không** đưa đơn trở lại `Processing`, mà giữ `Expired`, đặt `PaymentStatus = Paid`, lưu `PaymentTransaction` và log cảnh báo cần hoàn tiền thủ công. Lý do: tồn kho đã trả lại có thể đã bán cho người khác, nên hồi sinh đơn có thể làm âm kho; còn từ chối IPN thì mất dấu khoản tiền khách đã trả.

## Considered Options

- **Hồi sinh đơn** (trừ kho lại, sang `Processing`): bị loại vì có thể thất bại khi hết hàng, và khiến job hết hạn không còn là điểm cuối đáng tin.
- **Từ chối IPN**: bị loại vì VNPay đã trừ tiền khách; hệ thống phải ghi nhận khoản tiền để hoàn.

## Consequences

- Thống kê doanh thu phải loại các đơn `Expired` dù `PaymentStatus = Paid`.
- `RspCode` trả cho VNPay trong tình huống này phải đối chiếu tài liệu chính thức khi cài đặt, không đoán.

## Bổ sung: đơn đã Cancelled

IPN thành công đến sau khi khách hoặc admin đã hủy đơn (`Cancelled`) được xử lý giống `Expired`: giữ `Cancelled`, đặt `PaymentStatus = Paid`, lưu giao dịch và log cảnh báo hoàn tiền thủ công. Kho và coupon đã hoàn đúng một lần lúc hủy nên IPN không đụng tới chúng. Vì vậy Revenue loại cả `Cancelled` lẫn `Expired` (xem `RevenueRules`).
