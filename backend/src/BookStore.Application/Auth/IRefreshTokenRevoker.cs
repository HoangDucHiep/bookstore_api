namespace BookStore.Application.Auth;

public interface IRefreshTokenRevoker
{
    /// <summary>
    /// Thu hồi toàn bộ refresh token đang hoạt động của user bằng một câu UPDATE duy nhất,
    /// nên cũng thu hồi được token vừa được request song song phát hành.
    /// Cố ý không nhận CancellationToken: client ngắt kết nối cũng không được làm dở việc thu hồi.
    /// </summary>
    Task<int> RevokeAllAsync(Guid userId, DateTime now);
}
