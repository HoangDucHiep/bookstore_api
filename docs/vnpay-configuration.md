# Cấu hình VNPay

Biến môi trường: `VnPay__TmnCode`, `VnPay__HashSecret`, `VnPay__BaseUrl`, `VnPay__ReturnUrl`, `VnPay__IpnUrl`, và `Order__PendingExpiryMinutes` (mặc định 15, từ 1 đến 1440).

## Quy tắc bật/tắt (không có cờ riêng)

- Bỏ trống cả bốn giá trị `TmnCode`, `HashSecret`, `BaseUrl`, `ReturnUrl`: VNPay **tắt**. App vẫn khởi động ở mọi môi trường (Development, test, Production).
  Khi VNPay tắt, checkout bằng VNPay và `POST /api/v1/payments/vnpay/create` trả **503** kèm thông điệp "chưa được cấu hình"; COD không bị ảnh hưởng.
- Điền một phần hoặc sai định dạng (URL không tuyệt đối, `BaseUrl` có query...): app **không khởi động** và nêu rõ tên biến sai.
- Production thiếu khóa VNPay chỉ làm VNPay báo 503 (chấp nhận được), nên sau khi deploy phải thử tạo thanh toán để chắc chắn đã cấu hình.
- `HashSecret` không bao giờ được log hay trả ra API.

## Ghi chú

- Đơn VNPay có tổng tiền 0 đồng (coupon 100% và phí ship 0) bị từ chối ở checkout (422), khách chọn COD.
- `ReturnUrl` không nên chứa các ký tự `* ! ( ) ~` vì cách URL-encode của mẫu VNPay (PHP, Java, .NET) khác nhau ở các ký tự này.
