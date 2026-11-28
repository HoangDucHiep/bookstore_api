using Microsoft.Extensions.Logging;

namespace BookStore.Application.Catalog;

internal static class CatalogCacheExtensions
{
    /// <summary>
    /// Xóa cache vùng sách sau khi transaction đã commit; lỗi cache không được làm hỏng thao tác đã ghi
    /// (cache tự hết hạn theo TTL).
    /// </summary>
    public static void InvalidateBooksBestEffort(this ICatalogCache cache, ILogger logger, string actionContext)
    {
        try
        {
            cache.Invalidate(CatalogCacheRegion.Books);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không invalidate được cache sách {ActionContext}.", actionContext);
        }
    }
}
