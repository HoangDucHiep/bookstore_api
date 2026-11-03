namespace BookStore.Application.Common.Exceptions;

/// <summary>Thông tin xác thực sai hoặc không còn hiệu lực (map sang 401).</summary>
public class UnauthorizedException(string message) : AppException(message);
