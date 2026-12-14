using BookStore.Domain.Common;

namespace BookStore.Domain.Orders;

/// <summary>Một dòng của Order: snapshot tên sách và Selling Price tại thời điểm checkout; không đổi khi sách bị sửa/xóa.</summary>
public class OrderItem
{
    private OrderItem() { }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public Guid BookId { get; private set; }
    public string BookTitleSnapshot { get; private set; } = "";
    public decimal UnitPrice { get; private set; }
    public int Quantity { get; private set; }
    public decimal LineTotal { get; private set; }

    public static OrderItem Create(Guid orderId, Guid bookId, string bookTitle, decimal unitPrice, int quantity)
    {
        if (bookId == Guid.Empty)
            throw new DomainException("Sách không hợp lệ.");
        if (string.IsNullOrWhiteSpace(bookTitle))
            throw new DomainException("Tên sách không được để trống.");
        if (unitPrice < 0 || unitPrice != decimal.Truncate(unitPrice))
            throw new DomainException("Đơn giá phải là số đồng nguyên không âm.");
        if (quantity < 1)
            throw new DomainException("Số lượng phải lớn hơn 0.");

        return new OrderItem
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            BookId = bookId,
            BookTitleSnapshot = bookTitle,
            UnitPrice = unitPrice,
            Quantity = quantity,
            LineTotal = unitPrice * quantity,
        };
    }
}
