using BookStore.Domain.Common;

namespace BookStore.Domain.Catalog;

/// <summary>Danh mục sách, tối đa 2 cấp (ParentId == null là cấp 1, có ParentId là cấp 2).</summary>
public class Category
{
    private Category() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public string Slug { get; private set; } = "";
    public Guid? ParentId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static Category Create(string name, string slug, Guid? parentId, DateTime now)
    {
        var category = new Category
        {
            Id = Guid.NewGuid(),
            CreatedAt = now,
        };
        category.Update(name, slug, parentId, now);
        return category;
    }

    public void Update(string name, string slug, Guid? parentId, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Tên danh mục không được để trống.");
        if (string.IsNullOrWhiteSpace(slug))
            throw new DomainException("Slug danh mục không được để trống.");
        if (parentId == Id)
            throw new DomainException("Danh mục không thể là danh mục cha của chính nó.");

        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
        ParentId = parentId;
        UpdatedAt = now;
    }
}
