namespace BookStore.Application.Orders;

/// <summary>Thông tin khách hàng tối thiểu hiển thị cho Admin trên chi tiết đơn.</summary>
public record AdminOrderCustomerResponse(Guid Id, string Email, string FullName, string? Phone);
