using BookStore.Application.Catalog.Books.Images;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookStore.Api.Features.Catalog;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/v1/admin/books/{bookId:guid}/images")]
public class AdminBookImagesController(IBookImageService imageService) : ControllerBase
{
    // Chặn body quá lớn từ sớm (5 MB cho ảnh + dư cho phần multipart); giới hạn 5 MB chính xác nằm ở service.
    private const string ListRouteName = "ListAdminBookImages";
    private const long MaxRequestBytes = 6 * 1024 * 1024;

    /// <summary>Danh sách ảnh của sách theo thứ tự hiển thị.</summary>
    [HttpGet(Name = ListRouteName)]
    [ProducesResponseType<IReadOnlyList<BookImageResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListAsync(Guid bookId, CancellationToken cancellationToken) =>
        Ok(await imageService.ListAsync(bookId, cancellationToken));

    /// <summary>Tải ảnh lên cho sách (jpg/png/webp, tối đa 5 MB, tối đa 6 ảnh/sách); ảnh đầu tiên tự thành ảnh chính.</summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [ProducesResponseType<BookImageResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UploadAsync(Guid bookId, IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        var created = await imageService.UploadAsync(bookId, stream, cancellationToken);
        return CreatedAtRoute(ListRouteName, new { bookId }, created);
    }

    /// <summary>Đặt một ảnh làm ảnh chính của sách (luôn đúng một ảnh chính).</summary>
    [HttpPut("{imageId:guid}/primary")]
    [ProducesResponseType<IReadOnlyList<BookImageResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetPrimaryAsync(Guid bookId, Guid imageId, CancellationToken cancellationToken) =>
        Ok(await imageService.SetPrimaryAsync(bookId, imageId, cancellationToken));

    /// <summary>Sắp xếp lại ảnh: gửi toàn bộ Id ảnh của sách theo thứ tự mới.</summary>
    [HttpPut("order")]
    [ProducesResponseType<IReadOnlyList<BookImageResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ReorderAsync(Guid bookId, ReorderBookImagesRequest request, CancellationToken cancellationToken) =>
        Ok(await imageService.ReorderAsync(bookId, request, cancellationToken));

    /// <summary>Xóa ảnh (record và file trên storage); nếu là ảnh chính thì ảnh kế tiếp được nâng lên.</summary>
    [HttpDelete("{imageId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteAsync(Guid bookId, Guid imageId, CancellationToken cancellationToken)
    {
        await imageService.DeleteAsync(bookId, imageId, cancellationToken);
        return NoContent();
    }
}
