namespace BookStore.Application.Catalog.Authors;

public record AuthorRequest(string Name, string? Bio = null);
