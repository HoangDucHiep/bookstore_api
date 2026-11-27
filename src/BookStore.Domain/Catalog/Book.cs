using BookStore.Domain.Common;

namespace BookStore.Domain.Catalog;

/// <summary>
/// Đầu sách. Xóa là xóa mềm (Deleted Book) để Order/Review cũ vẫn tham chiếu được;
/// Discontinued là sách vẫn hiển thị nhưng ngừng bán.
/// </summary>
public class Book
{
    private readonly List<BookAuthor> _bookAuthors = [];

    private Book() { }

    public Guid Id { get; private set; }
    public string Title { get; private set; } = "";
    public string Slug { get; private set; } = "";
    public string? Isbn { get; private set; }
    public string? Description { get; private set; }
    public decimal Price { get; private set; }
    public decimal? DiscountPrice { get; private set; }
    public int Stock { get; private set; }
    public int? PublishedYear { get; private set; }
    public int? Pages { get; private set; }
    public Guid CategoryId { get; private set; }
    public Guid PublisherId { get; private set; }
    public bool IsDiscontinued { get; private set; }
    public decimal AverageRating { get; private set; }
    public int ReviewCount { get; private set; }
    public int SoldCount { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyCollection<BookAuthor> BookAuthors => _bookAuthors;

    /// <summary>Selling Price: giá khuyến mãi nếu có, ngược lại là giá gốc.</summary>
    public decimal SellingPrice => DiscountPrice ?? Price;

    public static Book Create(
        string title, string slug, string? isbn, string? description,
        decimal price, decimal? discountPrice, int stock, int? publishedYear, int? pages,
        Guid categoryId, Guid publisherId, bool isDiscontinued, IEnumerable<Guid> authorIds, DateTime now)
    {
        var book = new Book
        {
            Id = Guid.NewGuid(),
            CreatedAt = now,
        };
        book.Update(title, slug, isbn, description, price, discountPrice, stock, publishedYear, pages,
            categoryId, publisherId, isDiscontinued, authorIds, now);
        return book;
    }

    public void Update(
        string title, string slug, string? isbn, string? description,
        decimal price, decimal? discountPrice, int stock, int? publishedYear, int? pages,
        Guid categoryId, Guid publisherId, bool isDiscontinued, IEnumerable<Guid> authorIds, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("Tên sách không được để trống.");
        if (string.IsNullOrWhiteSpace(slug))
            throw new DomainException("Slug sách không được để trống.");
        if (price < 0)
            throw new DomainException("Giá gốc không được âm.");
        if (price != Math.Truncate(price) || discountPrice is { } whole && whole != Math.Truncate(whole))
            throw new DomainException("Giá phải là số nguyên VND.");
        if (discountPrice is { } discount && (discount < 0 || discount >= price))
            throw new DomainException("Giá khuyến mãi phải lớn hơn hoặc bằng 0 và thấp hơn giá gốc.");
        if (stock < 0)
            throw new DomainException("Tồn kho không được âm.");

        var distinctAuthorIds = authorIds.Distinct().ToList();
        if (distinctAuthorIds.Count == 0)
            throw new DomainException("Sách phải có ít nhất một tác giả.");

        Title = title.Trim();
        Slug = slug.Trim().ToLowerInvariant();
        Isbn = string.IsNullOrWhiteSpace(isbn) ? null : isbn.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Price = price;
        DiscountPrice = discountPrice;
        Stock = stock;
        PublishedYear = publishedYear;
        Pages = pages;
        CategoryId = categoryId;
        PublisherId = publisherId;
        IsDiscontinued = isDiscontinued;
        SyncAuthors(distinctAuthorIds);
        UpdatedAt = now;
    }

    public void Delete(DateTime now)
    {
        if (IsDeleted)
            throw new DomainException("Sách đã bị xóa.");

        IsDeleted = true;
        DeletedAt = now;
        UpdatedAt = now;
    }

    private void SyncAuthors(List<Guid> authorIds)
    {
        _bookAuthors.RemoveAll(ba => !authorIds.Contains(ba.AuthorId));
        foreach (var authorId in authorIds.Where(id => _bookAuthors.All(ba => ba.AuthorId != id)))
            _bookAuthors.Add(new BookAuthor(Id, authorId));
    }
}
