namespace BookStore.Application.Common.Interfaces;

/// <summary>User đang gọi API, lấy từ access token; các service dùng để kiểm tra quyền sở hữu.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>Id của user; null khi chưa đăng nhập.</summary>
    Guid? UserId { get; }

    bool IsAdmin { get; }
}
