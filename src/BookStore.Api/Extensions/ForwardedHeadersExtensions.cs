using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace BookStore.Api.Extensions;

public static class ForwardedHeadersExtensions
{
    /// <summary>
    /// Cấu hình xử lý <c>X-Forwarded-For</c> và <c>X-Forwarded-Proto</c> từ reverse proxy đáng tin cậy.
    /// Mặc định chỉ tin loopback; không xóa <c>KnownProxies</c>/<c>KnownIPNetworks</c> để tránh giả mạo IP.
    /// </summary>
    public static IServiceCollection AddAppForwardedHeaders(this IServiceCollection services, IConfiguration config)
    {
        var knownProxies = config.GetStringList("ForwardedHeaders:KnownProxies");
        var knownNetworks = config.GetStringList("ForwardedHeaders:KnownNetworks");
        var forwardLimit = config.GetValue<int?>("ForwardedHeaders:ForwardLimit");

        // Parse ngay lúc đăng ký để cấu hình sai báo lỗi rõ ràng khi khởi động thay vì lỗi mơ hồ ở request đầu tiên.
        var proxyAddresses = knownProxies
            .Select(p => ParseOrThrow("ForwardedHeaders:KnownProxies", p, IPAddress.TryParse(p, out var ip) ? ip : null))
            .ToList();
        var networks = knownNetworks
            .Select(n => ParseOrThrow(
                "ForwardedHeaders:KnownNetworks", n, System.Net.IPNetwork.TryParse(n, out var net) ? net : (System.Net.IPNetwork?)null))
            .ToList();

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            if (forwardLimit is { } limit)
                options.ForwardLimit = limit;

            foreach (var proxy in proxyAddresses)
                options.KnownProxies.Add(proxy);

            foreach (var network in networks)
                options.KnownIPNetworks.Add(network);
        });

        return services;
    }

    /// <summary>
    /// Cảnh báo một lần khi chạy ngoài Development mà chưa khai báo proxy tin cậy: sau reverse proxy,
    /// mọi user sẽ dùng chung một bucket rate limit (IP của proxy) và HTTPS redirection có thể bị lặp.
    /// </summary>
    public static void WarnIfNoTrustedProxies(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
            return;

        var config = app.Configuration;
        if (config.GetStringList("ForwardedHeaders:KnownProxies").Length > 0 ||
            config.GetStringList("ForwardedHeaders:KnownNetworks").Length > 0)
            return;

        app.Logger.LogWarning(
            "Chưa cấu hình ForwardedHeaders:KnownProxies hoặc ForwardedHeaders:KnownNetworks. " +
            "Nếu app chạy sau reverse proxy, X-Forwarded-For/Proto bị bỏ qua: mọi user dùng chung một bucket rate limit " +
            "(IP của proxy) và HTTPS redirection có thể lặp vô hạn. Xem docs/forwarded-headers.md.");
    }

    private static T ParseOrThrow<T>(string setting, string value, T? parsed)
        where T : struct =>
        parsed ?? throw new InvalidOperationException(
            $"Cấu hình {setting} không hợp lệ: không parse được giá trị '{value}'.");

    private static T ParseOrThrow<T>(string setting, string value, T? parsed)
        where T : class =>
        parsed ?? throw new InvalidOperationException(
            $"Cấu hình {setting} không hợp lệ: không parse được giá trị '{value}'.");
}
