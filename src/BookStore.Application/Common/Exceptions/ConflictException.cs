namespace BookStore.Application.Common.Exceptions;

/// <summary>Xung đột trạng thái, vd hết hàng hoặc trùng dữ liệu.</summary>
public class ConflictException(string message) : AppException(message);
