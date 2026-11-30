# BookStore

Ngôn ngữ nghiệp vụ của cửa hàng sách online: bán sách, giỏ hàng, coupon, đơn hàng, thanh toán VNPay/COD và review.

## People

**Guest**:
Người chưa đăng nhập; chỉ xem và tìm sách, xem review.
_Avoid_: Anonymous user, visitor

**Customer**:
Người đã đăng ký và xác nhận email, có thể mua hàng, viết **Review** và quản lý **Wishlist**.
_Avoid_: Buyer, client, user (khi nói về vai trò nghiệp vụ)

**Admin**:
Người vận hành cửa hàng, quản lý catalog, **Coupon**, **Order** và kiểm duyệt **Review**.
_Avoid_: Staff, moderator

## Catalog

**Book**:
Một đầu sách được bán trong cửa hàng, thuộc một **Category**.
_Avoid_: Product, item

**Category**:
Nhóm phân loại **Book**, tối đa hai cấp (danh mục cha và danh mục con); xem danh mục cha bao gồm cả sách của các danh mục con.
_Avoid_: Genre, tag

**Selling Price**:
Giá bán thực tế của một **Book** tại một thời điểm: giá khuyến mãi nếu có (luôn thấp hơn giá gốc), ngược lại là giá gốc.
_Avoid_: Current price, effective price, final price

**Discontinued**:
Trạng thái của **Book** vẫn hiển thị trong catalog nhưng ngừng bán, không thể cho vào **Cart** hay **Checkout**.
_Avoid_: Inactive, disabled, hidden

**Deleted Book**:
**Book** bị gỡ khỏi catalog công khai nhưng vẫn được các **Order** và **Review** cũ tham chiếu.
_Avoid_: Removed, archived

## Shopping

**Cart**:
Danh sách sách một **Customer** định mua; không giữ chỗ tồn kho.
_Avoid_: Basket, bag

**Cart Item**:
Một **Book** cùng số lượng trong **Cart**; bị đánh dấu không hợp lệ khi sách **Discontinued**, bị xóa hoặc vượt tồn kho.
_Avoid_: Line, cart line

**Wishlist**:
Danh sách sách **Customer** muốn theo dõi, không ảnh hưởng tồn kho hay giá.
_Avoid_: Favorites, saved items

## Coupon

**Coupon**:
Mã giảm giá áp lên tổng tiền sách của một **Order** (không áp lên phí ship); mỗi **Order** tối đa một mã.
_Avoid_: Voucher, promo code, discount code

Giới hạn lượt dùng: `UsageLimit` rỗng (null) = không giới hạn tổng lượt, `UsageLimit` = 0 = không bao giờ dùng được; `PerUserLimit` = 0 = không giới hạn theo từng **Customer**.

**Coupon Usage**:
Bản ghi một **Customer** đã dùng một **Coupon** cho một **Order** cụ thể.
_Avoid_: Redemption

**Coupon Release**:
Việc trả lại lượt dùng **Coupon** khi **Order** bị **Cancellation** hoặc **Expiry**, xóa **Coupon Usage** tương ứng.
_Avoid_: Coupon refund, rollback

## Ordering

**Checkout**:
Hành động biến toàn bộ **Cart** thành một **Order**; thất bại toàn bộ nếu có bất kỳ **Cart Item** không hợp lệ hoặc **Coupon** không còn hợp lệ.
_Avoid_: Place order, purchase

**Order**:
Cam kết mua hàng của một **Customer**, mang trạng thái riêng và **Payment Status** riêng.
_Avoid_: Purchase, transaction, invoice

**Order Number**:
Mã đơn dễ đọc cho người, gồm ngày đặt (giờ Việt Nam) và số thứ tự trong ngày, vd `BK20261127-0001`.
_Avoid_: Order code, order ID

**Order Item**:
Một dòng trong **Order**, ghi lại tên sách và **Selling Price** tại thời điểm **Checkout**.
_Avoid_: Line item, order line

**Cancellation**:
Việc **Customer** hoặc **Admin** chủ động hủy **Order** trước khi giao; hoàn tồn kho và thực hiện **Coupon Release**.
_Avoid_: Void, abort

**Expiry**:
Việc hệ thống tự kết thúc **Order** VNPay chưa thanh toán khi quá hạn; hoàn tồn kho và thực hiện **Coupon Release**. Khác với **Cancellation** vì không ai chủ động hủy.
_Avoid_: Timeout, auto-cancel

## Address

**Tỉnh/Thành (Province)**:
Đơn vị hành chính cấp 1 trong mô hình hai cấp sau sáp nhập ngày 1/7/2025; dữ liệu nằm trong bảng tra cứu `Provinces` (34 tỉnh/thành), seed từ `src/BookStore.Infrastructure/Persistence/Seed/Data/vn-administrative-units.json`.

**Phường/Xã (Ward)**:
Đơn vị hành chính cấp 2 thuộc một **Province** trong mô hình sau sáp nhập ngày 1/7/2025; có 3.321 đơn vị và không còn cấp quận/huyện. Dữ liệu nằm trong bảng tra cứu `Wards`, seed cùng file JSON.

**AddressLine**:
Phần địa chỉ gồm số nhà và tên đường.

## Payment

**Payment Method**:
Cách **Customer** trả tiền cho **Order**: VNPay (trả trước online) hoặc COD (trả khi nhận hàng).
_Avoid_: Payment type, gateway

**Payment Status**:
Tình trạng tiền của **Order**: chưa trả, đã trả, hoặc đã hoàn (hoàn thủ công ngoài hệ thống).
_Avoid_: Payment state

**Payment Attempt**:
Một lần **Customer** được chuyển sang VNPay để trả tiền cho **Order**; một **Order** có thể có nhiều lần cho tới khi thành công hoặc **Expiry**.
_Avoid_: Payment, transaction (khi nói chung chung)

**IPN**:
Thông báo server-to-server từ VNPay về kết quả một **Payment Attempt**; là nguồn sự thật duy nhất để đổi **Payment Status**.
_Avoid_: Callback, webhook, return URL

**Late Payment**:
**IPN** thành công đến sau khi **Order** đã **Expiry**; đơn không được hồi sinh mà cần hoàn tiền thủ công.
_Avoid_: Delayed payment

**Revenue**:
Tổng tiền của các **Order** đã trả tiền, trừ đơn đã hoàn và **Late Payment**, tính theo ngày trả tiền (giờ Việt Nam).
_Avoid_: Sales, turnover, GMV

## Maintenance

**Data cleanup job (DataCleanupWorker)**:
Job chạy mỗi giờ để xóa token hết hạn/đã dùng sau 7 ngày lưu giữ, email `Sent` sau 30 ngày và `Failed` sau 90 ngày; xóa **Book**/**Coupon** đã xóa mềm sau 30 ngày nếu không còn tham chiếu; chuyển Payment Attempt `Pending` cũ hơn 24 giờ thành `Expired` khi đơn không còn chờ thanh toán. IPN thành công đến muộn trên Attempt `Expired` vẫn được xử lý theo ADR 0001.

## Review

**Verified Purchase**:
Điều kiện để **Customer** viết **Review** về một **Book**: có ít nhất một **Order** hoàn thành chứa sách đó.
_Avoid_: Confirmed buyer

**Review**:
Đánh giá 1–5 sao kèm nhận xét của một **Customer** về một **Book**; mỗi **Customer** tối đa một **Review** cho mỗi **Book**.
_Avoid_: Comment, feedback, rating (khi nói cả review)

**Hidden Review**:
**Review** bị **Admin** ẩn vì vi phạm; không hiển thị, không tính vào điểm trung bình, và tác giả không sửa được.
_Avoid_: Deleted review, moderated review
