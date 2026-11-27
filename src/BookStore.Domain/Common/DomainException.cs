namespace BookStore.Domain.Common;

/// <summary>Ném khi một thao tác vi phạm quy tắc nghiệp vụ của entity (vd chuyển trạng thái sai).</summary>
public class DomainException(string message) : Exception(message);
