using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using AccountsLens.Application.Options;

namespace AccountsLens.Application.Extensions;

public static class ReverseProxyServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationReverseProxy(this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<ReverseProxyOptions>()
            .Bind(configuration.GetSection(ReverseProxyOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(options => options.KnownProxies is not null && options.KnownProxies.All(value =>
                IPAddress.TryParse(value, out var address) &&
                !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any)),
                "ReverseProxy:KnownProxies must contain explicit IP addresses.")
            .Validate(options => options.KnownNetworks is not null && options.KnownNetworks.All(value =>
                System.Net.IPNetwork.TryParse(value, out var network) && network.PrefixLength > 0),
                "ReverseProxy:KnownNetworks must contain valid CIDRs; /0 is not allowed.")
            .Validate(options => !options.Enabled ||
                (options.KnownProxies?.Length ?? 0) + (options.KnownNetworks?.Length ?? 0) > 0,
                "Enabling ReverseProxy requires explicit KnownProxies or KnownNetworks.")
            .ValidateOnStart();

        services.AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<ReverseProxyOptions>>((options, settings) =>
            {
                var proxy = settings.Value;
                options.ForwardedHeaders = proxy.Enabled
                    ? ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
                    : ForwardedHeaders.None;
                options.ForwardLimit = proxy.ForwardLimit;
                // 框架默认包含 loopback 信任；模板仅接受显式配置的代理。
                options.KnownProxies.Clear();
                options.KnownIPNetworks.Clear();
                foreach (var address in proxy.KnownProxies)
                {
                    options.KnownProxies.Add(IPAddress.Parse(address));
                }
                foreach (var network in proxy.KnownNetworks)
                {
                    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
                }
            });
        return services;
    }

    public static IApplicationBuilder UseApplicationForwardedHeaders(this IApplicationBuilder app)
    {
        // 无远端地址时不能验证代理身份；框架自身允许 null，因此在边界处跳过。
        return app.UseWhen(context => context.Connection.RemoteIpAddress is not null,
            branch => branch.UseForwardedHeaders());
    }
}
