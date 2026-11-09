namespace BookStore.Domain.Orders;

/// <summary>
/// Bộ đếm số thứ tự đơn theo ngày (giờ Việt Nam). Chỉ được tăng bằng một câu upsert nguyên tử
/// trong transaction checkout nên không có method nghiệp vụ ở đây.
/// </summary>
public class OrderNumberCounter
{
    private OrderNumberCounter() { }

    public DateOnly Date { get; private set; }
    public int LastValue { get; private set; }
}
