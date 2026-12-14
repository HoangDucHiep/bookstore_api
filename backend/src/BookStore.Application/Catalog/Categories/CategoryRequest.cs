namespace BookStore.Application.Catalog.Categories;

/// <summary>
/// Slug để trống: khi tạo thì sinh từ tên; khi cập nhật thì giữ nguyên slug hiện tại.
/// Slug chỉ đổi khi request gửi một giá trị không trống.
/// </summary>
public record CategoryRequest(string Name, string? Slug = null, Guid? ParentId = null);
