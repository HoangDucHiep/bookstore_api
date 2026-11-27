namespace BookStore.Domain.Catalog;

/// <summary>Bảng nối nhiều-nhiều giữa Book và Author.</summary>
public class BookAuthor
{
    private BookAuthor() { }

    internal BookAuthor(Guid bookId, Guid authorId)
    {
        BookId = bookId;
        AuthorId = authorId;
    }

    public Guid BookId { get; private set; }
    public Guid AuthorId { get; private set; }
}
