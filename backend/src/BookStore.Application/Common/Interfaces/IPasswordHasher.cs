namespace BookStore.Application.Common.Interfaces;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string hash, string password);

    /// <summary>Hash hợp lệ của một mật khẩu ngẫu nhiên, để verify giả khi email không tồn tại (chống đo thời gian).</summary>
    string DummyHash { get; }
}
