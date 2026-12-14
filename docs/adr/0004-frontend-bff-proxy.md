# 0004. Frontend gọi API qua proxy của Next.js, token nằm trong cookie httpOnly

Trạng thái: chấp nhận

## Bối cảnh

Backend trả `accessToken` và `refreshToken` trong body JSON, không đặt cookie. Frontend (Next.js) deploy trên Vercel, khác origin với API trên EC2.
Nếu trình duyệt gọi thẳng API thì phải cấu hình CORS có credentials, và token phải nằm ở nơi JavaScript đọc được (localStorage), dễ bị XSS lấy trộm.

## Quyết định

- Trình duyệt chỉ gọi `/api/...` của Next. Route handler `frontend/src/app/api/[...path]/route.ts` chuyển tiếp sang backend (`API_BASE_URL`).
- Khi đăng nhập, route handler giữ cả hai token trong cookie `httpOnly`, `SameSite=Lax` (`Secure` ở production) và chỉ trả `{ ok: true }` về trình duyệt.
- Route handler gắn `Authorization: Bearer` từ cookie. Gặp 401 thì dùng refresh token để lấy cặp mới (backend xoay vòng token, xem ADR 0002) rồi gọi lại đúng một lần.
- Đăng xuất: route handler gửi refresh token từ cookie cho backend để thu hồi, rồi xóa cookie.
- `src/proxy.ts` chuyển hướng sớm các trang cần đăng nhập về `/login`. Đây chỉ là tiện ích giao diện; quyền thật vẫn do backend kiểm.

## Hệ quả

- Backend không cần đổi CORS cho frontend.
- Token không lộ cho JavaScript trên trang.
- Thêm một bước nhảy qua server Next (độ trễ nhỏ). Biến môi trường `API_BASE_URL` bắt buộc trên Vercel.
- `VnPay__ReturnUrl` phải trỏ tới `https://<domain frontend>/payments/vnpay/return`; trang này chỉ hiển thị kết quả, trạng thái đơn vẫn do IPN cập nhật.
