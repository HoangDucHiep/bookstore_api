namespace BookStore.Domain.Orders;

/// <summary>Ai chủ động hủy đơn; quyết định đơn nào được phép hủy (PRD, "Order status flow").</summary>
public enum CancellationActor
{
    Customer,
    Admin,
}
