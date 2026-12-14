using BookStore.Domain.Common;

namespace BookStore.Domain.Catalog;

public class Publisher
{
    private Publisher() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static Publisher Create(string name, DateTime now)
    {
        var publisher = new Publisher
        {
            Id = Guid.NewGuid(),
            CreatedAt = now,
        };
        publisher.Update(name, now);
        return publisher;
    }

    public void Update(string name, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Tên nhà xuất bản không được để trống.");

        Name = name.Trim();
        UpdatedAt = now;
    }
}
