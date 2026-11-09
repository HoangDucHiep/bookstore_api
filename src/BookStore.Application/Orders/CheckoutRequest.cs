using BookStore.Domain.Orders;

namespace BookStore.Application.Orders;

/// <summary>
/// Chỉ nhận lựa chọn của khách. Giá, tổng tiền, số lượng và trạng thái luôn do server lấy từ giỏ và DB;
/// mọi trường khác client gửi lên bị bỏ qua. PaymentMethod hiện chỉ hỗ trợ COD.
/// </summary>
public record CheckoutRequest(Guid AddressId, PaymentMethod? PaymentMethod, string? CouponCode, string? Note);
