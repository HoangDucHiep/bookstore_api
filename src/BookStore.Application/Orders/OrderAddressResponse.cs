namespace BookStore.Application.Orders;

/// <summary>Địa chỉ giao hàng đã snapshot vào đơn.</summary>
public record OrderAddressResponse(
    string ReceiverName, string Phone, string Province, string District, string Ward, string Street);
