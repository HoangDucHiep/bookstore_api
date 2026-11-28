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

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            if (forwardLimit is { } limit)
                options.ForwardLimit = limit;

            foreach (var proxy in knownProxies)
                options.KnownProxies.Add(IPAddress.Parse(proxy));

            foreach (var network in knownNetworks)
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        });

        return services;
    }
}
