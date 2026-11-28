namespace BookStore.Domain.Orders;

/// <summary>Dữ liệu một dòng hàng (đã chốt giá từ DB) dùng để dựng <see cref="Order"/>.</summary>
public record OrderLine(Guid BookId, string BookTitle, decimal UnitPrice, int Quantity);
