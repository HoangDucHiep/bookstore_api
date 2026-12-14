namespace BookStore.Application.Catalog.Books.Images;

/// <summary>Danh sách Id ảnh theo thứ tự mới; phải gồm đúng toàn bộ ảnh hiện có của sách.</summary>
public record ReorderBookImagesRequest(IReadOnlyList<Guid> ImageIds);
