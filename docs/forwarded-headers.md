# Reverse Proxy & ForwardedHeaders

Khi chạy sau reverse proxy (Render, Railway, Fly.io, Nginx), `UseForwardedHeaders` đọc `X-Forwarded-For` và `X-Forwarded-Proto` để rate limiter và HTTPS redirection dùng đúng IP và scheme thật của client.

Mặc định chỉ tin proxy loopback; **không** tin header chuyển tiếp từ nguồn lạ để tránh giả mạo IP vượt rate limit.

Cấu hình proxy tin cậy (mảng hoặc chuỗi ngăn cách bởi dấu phẩy):
- `ForwardedHeaders__KnownProxies`: danh sách IP proxy (vd `10.0.0.5`)
- `ForwardedHeaders__KnownNetworks`: danh sách dải CIDR (vd `172.16.0.0/12`)
- `ForwardedHeaders__ForwardLimit`: số hop tối đa (mặc định `1`)
