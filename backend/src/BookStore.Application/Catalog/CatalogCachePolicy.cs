using BookStore.Application.Catalog.Books;
using BookStore.Application.Common.Models;

namespace BookStore.Application.Catalog;

/// <summary>
/// Quy định request nào được cache để người gọi ẩn danh không thể tạo vô hạn key khác nhau (Search tự do, Page lớn tùy ý).
/// </summary>
internal static class CatalogCachePolicy
{
    public const int MaxCachedPage = 10;
    public const int MaxCachedPageSize = 100;

    public static bool IsCacheable(int page, int pageSize) =>
        page is >= 1 and <= MaxCachedPage && pageSize is >= 1 and <= MaxCachedPageSize;

    /// <summary>Đóng băng mảng Authors để object dùng chung giữa các request không bị sửa từ bên ngoài.</summary>
    public static PagedResult<BookListItemResponse> Freeze(PagedResult<BookListItemResponse> result) =>
        new(
            Array.AsReadOnly(result.Items.Select(b => b with { Authors = Array.AsReadOnly(b.Authors.ToArray()) }).ToArray()),
            result.Page, result.PageSize, result.TotalCount);

    public static PagedResult<T> Freeze<T>(PagedResult<T> result) =>
        new(Array.AsReadOnly(result.Items.ToArray()), result.Page, result.PageSize, result.TotalCount);
}
