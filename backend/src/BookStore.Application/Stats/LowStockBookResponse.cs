namespace BookStore.Application.Stats;

public record LowStockBookResponse(Guid Id, string Title, string Slug, int Stock);
