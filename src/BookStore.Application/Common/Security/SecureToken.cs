using System.Security.Cryptography;
using System.Text;

namespace BookStore.Application.Common.Security;

/// <summary>Token ngẫu nhiên an toàn gửi cho user; DB chỉ lưu hash SHA-256 của nó.</summary>
public static class SecureToken
{
    private const int ByteLength = 32;

    /// <summary>Sinh token 256 bit ở dạng base64url (an toàn khi đặt trong URL).</summary>
    public static string Generate() => Base64Url(RandomNumberGenerator.GetBytes(ByteLength));

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
