namespace BookStore.Domain.Orders;

/// <summary>Bản sao địa chỉ giao hàng tại lúc đặt; đổi/xóa Address sau đó không ảnh hưởng đơn. Province/Ward là TÊN (lịch sử dạng text, không FK).</summary>
public record ShippingAddressSnapshot(
    string ReceiverName, string Phone, string Province, string Ward, string AddressLine);
