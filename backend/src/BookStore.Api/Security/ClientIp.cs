using System.Net;
using System.Net.Sockets;

namespace BookStore.Api.Security;

/// <summary>
/// IP của client để gửi vào vnp_IpAddr. Chỉ đọc <c>Connection.RemoteIpAddress</c>: khi chạy sau proxy, middleware ForwardedHeaders
/// (chỉ tin proxy đã cấu hình) đã thay giá trị này bằng IP thật, nên không tự đọc X-Forwarded-For từ header request không đáng tin.
/// </summary>
public static class ClientIp
{
    /// <summary>
    /// Giá trị thay thế khi không có IP hoặc là loopback IPv6 (::1). Tài liệu VNPay chỉ nêu ví dụ IPv4 (13.160.92.202) cho vnp_IpAddr
    /// (độ dài 7-45) nên dùng một IPv4 loopback hợp lệ thay vì "::1" khi chạy local.
    /// </summary>
    public const string Fallback = "127.0.0.1";

    public static string Resolve(HttpContext httpContext) => Normalize(httpContext.Connection.RemoteIpAddress);

    public static string Normalize(IPAddress? address)
    {
        if (address is null)
            return Fallback;
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address) && address.AddressFamily == AddressFamily.InterNetworkV6)
            return Fallback;
        return address.ToString();
    }
}
