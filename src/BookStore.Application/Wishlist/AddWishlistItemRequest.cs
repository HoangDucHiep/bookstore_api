namespace BookStore.Application.Wishlist;

/// <summary>Yêu cầu thêm sách vào wishlist (thêm trùng vẫn thành công, không tạo dòng thứ hai).</summary>
public record AddWishlistItemRequest(Guid BookId);
