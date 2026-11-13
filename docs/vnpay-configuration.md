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

## ReturnUrl và IPN URL

- `VnPay__ReturnUrl` (gửi trong mỗi URL thanh toán, `vnp_ReturnUrl`): trang khách quay về sau khi thanh toán. Trỏ tới API `https://<host>/api/v1/payments/vnpay/return` để lấy JSON kết quả hiển thị, hoặc trỏ tới trang frontend rồi frontend gọi endpoint này với nguyên query. Endpoint **chỉ verify chữ ký và hiển thị, không đổi trạng thái đơn**.
- **IPN URL không gửi trong URL thanh toán**: phải đăng ký trong cổng quản trị merchant của VNPay (sandbox: https://sandbox.vnpayment.vn/merchantv2/, mục cấu hình IPN URL của terminal) với giá trị `https://<host>/api/v1/payments/vnpay/ipn`. VNPay gọi bằng **GET**, bắt buộc HTTPS, URL phải truy cập được từ internet (local dùng ngrok/cloudflared). `VnPay__IpnUrl` trong cấu hình chỉ để ghi nhớ giá trị đã đăng ký, app không dùng nó khi ký.
- IPN luôn trả HTTP 200 kèm JSON `{"RspCode","Message"}`: `00` thành công, `01` không thấy giao dịch, `02` đã xác nhận trước đó, `04` sai số tiền, `97` sai chữ ký, `99` lỗi khác. VNPay gọi lại tối đa 10 lần, cách nhau 5 phút, với mọi mã khác `00`/`02`.
- IPN và ReturnUrl chỉ tin chữ ký HMAC-SHA512; đừng thêm xác thực khác cho hai endpoint này. Thanh toán đến muộn trên đơn đã hết hạn/bị hủy được ghi nhận (`PaymentStatus = Paid`, đơn giữ nguyên) và log cảnh báo `Thanh toán đến muộn`/`Thanh toán thừa` để hoàn tiền thủ công.
- Chữ ký callback chấp nhận cả hai cách xử lý tham số rỗng của VNPay (ký `key=` hoặc bỏ qua). URL-encode theo kiểu PHP `urlencode` (`~ ! * ( )` đều thành `%XX`); các trường VNPay gửi về trong IPN là chữ-số nên không bị ảnh hưởng, riêng `vnp_OrderInfo` do app đã bỏ ký tự đặc biệt.
