namespace BookStore.Application.Carts;

/// <summary>Lý do một dòng trong giỏ hàng bị đánh dấu không hợp lệ khi xem giỏ.</summary>
public static class CartItemInvalidReasons
{
    public const string Deleted = "Deleted";
    public const string Discontinued = "Discontinued";
    public const string ExceedsStock = "ExceedsStock";

    /// <summary>Lý do không hợp lệ của một dòng (null nếu hợp lệ); dùng chung cho xem giỏ và checkout để hai nơi không lệch nhau.</summary>
    public static string? For(bool isDeleted, bool isDiscontinued, int quantity, int stock)
    {
        if (isDeleted)
            return Deleted;
        if (isDiscontinued)
            return Discontinued;
        if (quantity > stock)
            return ExceedsStock;
        return null;
    }
}
