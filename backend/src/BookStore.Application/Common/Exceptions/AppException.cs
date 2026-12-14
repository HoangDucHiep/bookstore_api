namespace BookStore.Application.Common.Exceptions;

/// <summary>Gốc của mọi lỗi nghiệp vụ có kiểu; middleware map từng loại sang HTTP status.</summary>
public abstract class AppException(string message) : Exception(message);
