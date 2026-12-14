namespace BookStore.Application.Catalog.Books.Images;

public record BookImageResponse(Guid Id, string Url, string ThumbnailUrl, bool IsPrimary, int SortOrder);
