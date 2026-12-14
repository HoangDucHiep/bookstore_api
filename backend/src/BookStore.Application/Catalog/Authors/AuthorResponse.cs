namespace BookStore.Application.Catalog.Authors;

public record AuthorResponse(Guid Id, string Name, string? Bio, DateTime CreatedAt, DateTime UpdatedAt);
