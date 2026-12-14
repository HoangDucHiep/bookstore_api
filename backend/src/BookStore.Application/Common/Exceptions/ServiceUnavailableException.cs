namespace BookStore.Application.Common.Exceptions;

/// <summary>Một phụ thuộc bên ngoài chưa được cấu hình hoặc chưa dùng được (vd VNPay thiếu khóa); map sang 503.</summary>
public class ServiceUnavailableException(string message) : AppException(message);
