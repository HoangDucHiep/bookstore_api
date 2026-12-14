namespace BookStore.Application.Orders;

/// <summary>Lý do hủy là tùy chọn; không có thì hệ thống ghi lý do mặc định theo người hủy.</summary>
public record CancelOrderRequest(string? Reason);
