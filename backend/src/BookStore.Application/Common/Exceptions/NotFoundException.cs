namespace BookStore.Application.Common.Exceptions;

/// <summary>Tài nguyên không tồn tại (hoặc thuộc về người khác).</summary>
public class NotFoundException(string message) : AppException(message);
