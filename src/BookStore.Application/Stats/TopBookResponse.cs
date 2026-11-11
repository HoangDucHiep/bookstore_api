namespace BookStore.Application.Stats;

public record TopBookResponse(Guid Id, string Title, string Slug, int SoldCount);
