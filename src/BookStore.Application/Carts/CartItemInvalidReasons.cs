namespace BookStore.Application.Carts;

/// <summary>Lý do một dòng trong giỏ hàng bị đánh dấu không hợp lệ khi xem giỏ.</summary>
public static class CartItemInvalidReasons
{
    public const string Deleted = "Deleted";
    public const string Discontinued = "Discontinued";
    public const string ExceedsStock = "ExceedsStock";
}
