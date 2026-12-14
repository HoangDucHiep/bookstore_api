using BookStore.Domain.Common;

namespace BookStore.Domain.Catalog;

public class Author
{
    private Author() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public string? Bio { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static Author Create(string name, string? bio, DateTime now)
    {
        var author = new Author
        {
            Id = Guid.NewGuid(),
            CreatedAt = now,
        };
        author.Update(name, bio, now);
        return author;
    }

    public void Update(string name, string? bio, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Tên tác giả không được để trống.");

        Name = name.Trim();
        Bio = string.IsNullOrWhiteSpace(bio) ? null : bio.Trim();
        UpdatedAt = now;
    }
}
