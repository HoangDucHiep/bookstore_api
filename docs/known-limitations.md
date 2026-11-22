# Hạn chế đã biết

- Tìm kiếm sách phân biệt dấu nhưng không phân biệt hoa thường: `lap trinh` không khớp `Lập trình`. Có thể mở rộng sau bằng tìm kiếm dựa trên extension `unaccent` của PostgreSQL.
- Khóa user thu hồi ngay mọi refresh token, nhưng access token JWT đã phát vẫn dùng được tới khi hết hạn (tối đa 15 phút).
- `EmailOutboxWorker` và `ExpireOrdersWorker` chưa có khóa giữa nhiều instance: chạy nhiều bản API cùng lúc có thể gửi email trùng. Cách mở rộng: lấy lô bằng `SELECT ... FOR UPDATE SKIP LOCKED`.
- Rate limiter chung (100 request/phút/IP) vẫn áp lên endpoint IPN của VNPay; IPN bị chặn tạm thời thì VNPay sẽ gọi lại.
- Job dọn dẹp (`DataCleanupWorker`): email `Failed` giữ nội dung (có thể chứa token) tới khi bị xóa sau 90 ngày; giao dịch VNPay `Expired` không bị xóa để đối soát.
- Migration địa chỉ 2 cấp xóa các địa chỉ đã lưu của user (text tự do không map được sang mã tỉnh/phường); snapshot địa chỉ trong đơn cũ giữ nguyên.
- `GET /api/v1/provinces` và `/provinces/{code}/wards` trả toàn bộ danh sách, không phân trang (dữ liệu nhỏ, cố định).
