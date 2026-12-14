namespace BookStore.Application.Catalog.Books;

/// <summary>Các kiểu sắp xếp hợp lệ cho danh sách sách công khai.</summary>
public static class BookSortBy
{
    public const string Newest = "newest";
    public const string PriceAsc = "price_asc";
    public const string PriceDesc = "price_desc";
    public const string Bestselling = "bestselling";
    public const string Rating = "rating";

    private static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        Newest, PriceAsc, PriceDesc, Bestselling, Rating,
    };

    public static bool IsValid(string? value) =>
        string.IsNullOrWhiteSpace(value) || Allowed.Contains(value.Trim());

    public static string Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? Newest : value.Trim().ToLowerInvariant();
}
