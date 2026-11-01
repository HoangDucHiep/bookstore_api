namespace BookStore.Application.Common.Exceptions;

/// <summary>Dữ liệu đầu vào không hợp lệ; <see cref="Errors"/> gom lỗi theo tên trường.</summary>
public class ValidationException(IDictionary<string, string[]> errors)
    : AppException("Một hoặc nhiều lỗi validate đã xảy ra.")
{
    public IDictionary<string, string[]> Errors { get; } = errors;
}
