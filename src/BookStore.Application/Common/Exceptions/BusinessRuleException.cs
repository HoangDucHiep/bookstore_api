namespace BookStore.Application.Common.Exceptions;

/// <summary>Vi phạm quy tắc nghiệp vụ dù request hợp lệ về cú pháp.</summary>
public class BusinessRuleException(string message) : AppException(message);
