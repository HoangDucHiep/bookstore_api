using BookStore.Domain.Common;

namespace BookStore.Domain.Catalog;

/// <summary>Ảnh của một sách (tối đa <see cref="MaxPerBook"/> ảnh, đúng một ảnh chính).</summary>
public class BookImage
{
    public const int MaxPerBook = 6;

    private BookImage() { }

    public Guid Id { get; private set; }
    public Book Book { get; private set; } = null!;
    public Guid BookId { get; private set; }
    public string Url { get; private set; } = "";
    public string ThumbnailUrl { get; private set; } = "";
    public int SortOrder { get; private set; }
    public bool IsPrimary { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static BookImage Create(Guid bookId, string url, string thumbnailUrl, int sortOrder, bool isPrimary, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(thumbnailUrl))
            throw new DomainException("Ảnh sách phải có đường dẫn ảnh và ảnh thu nhỏ.");
        if (sortOrder < 0)
            throw new DomainException("Thứ tự ảnh không được âm.");

        return new BookImage
        {
            Id = Guid.NewGuid(),
            BookId = bookId,
            Url = url,
            ThumbnailUrl = thumbnailUrl,
            SortOrder = sortOrder,
            IsPrimary = isPrimary,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public void MakePrimary(DateTime now)
    {
        IsPrimary = true;
        UpdatedAt = now;
    }

    public void ClearPrimary(DateTime now)
    {
        IsPrimary = false;
        UpdatedAt = now;
    }

    public void MoveTo(int sortOrder, DateTime now)
    {
        if (sortOrder < 0)
            throw new DomainException("Thứ tự ảnh không được âm.");

        SortOrder = sortOrder;
        UpdatedAt = now;
    }
}
