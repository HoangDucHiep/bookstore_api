namespace BookStore.Application.Catalog;

/// <summary>Phân vùng cache theo loại dữ liệu để invalidate độc lập giữa danh mục và sách.</summary>
public enum CatalogCacheRegion
{
    Categories = 0,
    Books = 1,
    Locations = 2,
}
