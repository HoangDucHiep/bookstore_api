namespace BookStore.Application.Common.Exceptions;

/// <summary>Exception nghiệp vụ muốn đính kèm dữ liệu máy đọc được vào ProblemDetails (vd danh sách item lỗi).</summary>
public interface IProblemExtensions
{
    IReadOnlyDictionary<string, object?> Extensions { get; }
}
