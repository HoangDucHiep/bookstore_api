namespace BookStore.Application.Catalog.Books.Images;

public interface IBookImageService
{
    Task<IReadOnlyList<BookImageResponse>> ListAsync(Guid bookId, CancellationToken cancellationToken);
    Task<BookImageResponse> UploadAsync(Guid bookId, Stream content, CancellationToken cancellationToken);
    Task<IReadOnlyList<BookImageResponse>> SetPrimaryAsync(Guid bookId, Guid imageId, CancellationToken cancellationToken);
    Task<IReadOnlyList<BookImageResponse>> ReorderAsync(Guid bookId, ReorderBookImagesRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid bookId, Guid imageId, CancellationToken cancellationToken);
}
