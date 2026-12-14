namespace BookStore.Application.Catalog.Books;

/// <summary>
/// Tham số tìm kiếm, lọc, sắp xếp và phân trang cho danh sách sách công khai.
/// Khoảng giá tính theo Selling Price (DiscountPrice ?? Price).
/// InStock=true: còn hàng (Stock &gt; 0 và chưa ngừng kinh doanh); InStock=false: hết hàng hoặc đã ngừng kinh doanh; bỏ trống: không lọc.
/// SortBy hỗ trợ: newest (mặc định), price_asc, price_desc, bestselling, rating.
/// </summary>
public record BookListQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    Guid? CategoryId = null,
    Guid? AuthorId = null,
    Guid? PublisherId = null,
    decimal? MinPrice = null,
    decimal? MaxPrice = null,
    bool? InStock = null,
    decimal? MinRating = null,
    string? SortBy = null);
