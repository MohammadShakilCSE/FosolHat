using Microsoft.AspNetCore.HttpOverrides;

namespace FosolHat.Api.Common;

/// <summary>
/// Settings from the "ReverseProxy" section of appsettings.
/// </summary>
public sealed class ReverseProxySettings
{
    public const string SectionName = "ReverseProxy";

    /// <summary>
    /// The networks the reverse proxy (nginx, Caddy, ...) sends requests from, e.g. "172.16.0.0/12" for Docker.
    /// Only requests from these addresses may say who the real visitor is (the X-Forwarded-For header).
    /// Empty: no proxy, every request's own address is the visitor's.
    /// </summary>
    public List<string> TrustedNetworks { get; set; } = [];
}

/// <summary>
/// Makes the API see the visitor's real IP address when it runs behind a reverse proxy.
/// Without this, every request has the proxy's address, so the login rate limit (20 a minute per address)
/// would be shared by all users at once.
/// </summary>
public static class ReverseProxySetup
{
    public static IServiceCollection AddReverseProxySupport(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection(ReverseProxySettings.SectionName).Get<ReverseProxySettings>()
            ?? new ReverseProxySettings();

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            if (settings.TrustedNetworks.Count == 0)
            {
                // No proxy configured: ignore the headers completely. (Careful: with empty trusted lists ASP.NET Core
                // would believe the headers from ANY address, so a visitor could dodge the rate limit by faking them.)
                options.ForwardedHeaders = ForwardedHeaders.None;
                return;
            }

            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

            // One proxy in front of the API: take only the address it added, never one a visitor typed in themselves.
            options.ForwardLimit = 1;

            // Trust exactly the configured networks. (The default trusts only this machine, which is wrong in Docker.)
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            foreach (var network in settings.TrustedNetworks)
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        });

        return services;
    }

    /// <summary>Warns at start-up when a server outside Development has no trusted proxy configured.</summary>
    public static void WarnIfNoTrustedProxy(this WebApplication app)
    {
        var settings = app.Configuration.GetSection(ReverseProxySettings.SectionName).Get<ReverseProxySettings>();
        var hasTrustedNetworks = settings != null && settings.TrustedNetworks.Count > 0;

        if (!app.Environment.IsDevelopment() && !hasTrustedNetworks)
        {
            app.Logger.LogWarning(
                "ReverseProxy:TrustedNetworks is empty. Behind a reverse proxy every user will share one login rate limit; " +
                "set it to the proxy's network (see docs/backend/README.md).");
        }
    }
}
