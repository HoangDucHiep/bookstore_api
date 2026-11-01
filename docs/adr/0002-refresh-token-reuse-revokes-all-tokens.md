# Dùng lại refresh token cũ thu hồi toàn bộ token của user

Refresh token có rotation. Khi một token đã bị thay thế được gửi lên lần nữa (dấu hiệu token bị đánh cắp), ta thu hồi **toàn bộ** refresh token còn hiệu lực của user đó, không chỉ chuỗi token sinh ra từ token bị dùng lại. Cách này đơn giản hơn (không cần lần theo `ReplacedByTokenHash`) và an toàn hơn (kẻ tấn công không giữ được phiên nào), đổi lại user phải đăng nhập lại trên mọi thiết bị. PRD bản đầu ghi "thu hồi toàn bộ chuỗi"; quyết định này thống nhất PRD với CLAUDE.md §5.4.
