# Gửi email qua Resend

Chọn bằng `Email__Provider=Smtp|Resend` (mặc định `Smtp`, dùng Mailpit khi dev). Giá trị lạ làm app dừng ngay lúc khởi động.

- Khi `Resend`, bắt buộc `Resend__ApiKey` và `Email__From` (địa chỉ/domain đã xác minh trên Resend); thiếu thì app dừng, thông báo chỉ nêu tên biến.
- Tùy chọn: `Resend__BaseUrl` (mặc định `https://api.resend.com`), `Resend__TimeoutSeconds` (mặc định 10).
- Gọi `POST /emails` với `Authorization: Bearer <key>`; lỗi non-2xx ném exception kèm mã HTTP và phần đầu response (đã cắt, bỏ key), outbox tự retry theo backoff.
- ApiKey không bao giờ được log hay đưa vào `LastError`.
