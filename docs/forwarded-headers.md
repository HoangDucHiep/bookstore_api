# Reverse Proxy & ForwardedHeaders

Khi chạy sau reverse proxy (Render, Railway, Fly.io, Nginx), `UseForwardedHeaders` đọc `X-Forwarded-For` và `X-Forwarded-Proto` để rate limiter và HTTPS redirection dùng đúng IP và scheme thật của client.

Mặc định chỉ tin proxy loopback; **không** tin header chuyển tiếp từ nguồn lạ để tránh giả mạo IP vượt rate limit.

Cấu hình proxy tin cậy (mảng hoặc chuỗi ngăn cách bởi dấu phẩy):
- `ForwardedHeaders__KnownProxies`: danh sách IP proxy (vd `10.0.0.5`)
- `ForwardedHeaders__KnownNetworks`: danh sách dải CIDR (vd `172.16.0.0/12`)
- `ForwardedHeaders__ForwardLimit`: số hop tối đa (mặc định `1`)

## Cảnh báo khi chưa cấu hình proxy tin cậy

Ngoài Development, nếu cả `ForwardedHeaders__KnownProxies` và `ForwardedHeaders__KnownNetworks` đều trống, app ghi **một** cảnh báo khi khởi động. Hậu quả khi chạy sau reverse proxy: `X-Forwarded-For`/`X-Forwarded-Proto` bị bỏ qua, nên mọi user dùng chung một bucket rate limit (IP của proxy, auth limiter bị cạn rất nhanh) và HTTPS redirection có thể lặp vô hạn vì app luôn thấy request là HTTP.

Cấu hình điển hình trên nền tảng hosting (Render, Railway, Fly.io): IP proxy thay đổi theo vùng nên khai báo cả dải mạng nội bộ của nền tảng, ví dụ `ForwardedHeaders__KnownNetworks=10.0.0.0/8,172.16.0.0/12,100.64.0.0/10` (xem tài liệu của nền tảng để lấy dải chính xác). Chỉ khai báo dải mà client bên ngoài không thể truy cập trực tiếp.

IP/CIDR sai định dạng làm app dừng khi khởi động với thông báo nêu rõ tên setting và giá trị lỗi. `UseHsts` và `UseHttpsRedirection` chỉ bật ở môi trường `Production`.

## Cấu hình CORS và rate limiting

- `Cors__AllowedOrigins`: danh sách origin được phép (phân cách bằng dấu phẩy hoặc dạng mảng). Production không cho wildcard; để trống nghĩa là không origin nào được phép. Development mặc định `http://localhost:3000`. Response expose các header `X-Correlation-Id`, `Retry-After`, `Location`.
- `RateLimiting__AuthPermitLimit` (mặc định 5/phút/IP), `RateLimiting__GlobalPermitLimit` (mặc định 100/phút/user hoặc IP), `RateLimiting__CouponValidatePermitLimit` (mặc định 10/phút): phải là số nguyên dương, được kiểm tra khi khởi động.
- Tắt limiter chỉ được phép ở Development/Testing: `RateLimiting__GlobalPermitLimit=0` (tắt global) hoặc `RateLimiting__Enabled=false` (tắt tất cả). Ở Production/Staging các giá trị này làm app không khởi động.
