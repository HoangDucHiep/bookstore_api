namespace BookStore.Application.Catalog.Categories;

public record CategoryRequest(string Name, string? Slug = null, Guid? ParentId = null);
