namespace BookStore.Application.Catalog.Categories;

public record CategoryResponse(
    Guid Id, string Name, string Slug, Guid? ParentId, DateTime CreatedAt, DateTime UpdatedAt);
