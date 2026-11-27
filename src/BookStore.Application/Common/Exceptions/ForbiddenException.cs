namespace BookStore.Application.Common.Exceptions;

/// <summary>Người dùng không đủ quyền thực hiện thao tác.</summary>
public class ForbiddenException(string message) : AppException(message);
