namespace BookStore.Domain.Orders;

/// <summary>Bản sao địa chỉ giao hàng tại lúc đặt; đổi/xóa Address sau đó không ảnh hưởng đơn.</summary>
public record ShippingAddressSnapshot(
    string ReceiverName, string Phone, string Province, string District, string Ward, string Street);
