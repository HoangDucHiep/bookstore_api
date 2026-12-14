namespace BookStore.Application.Catalog.Publishers;

public record PublisherResponse(Guid Id, string Name, DateTime CreatedAt, DateTime UpdatedAt);
