using System.Text;
using System.Threading.RateLimiting;
using FosolHat.Application.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;

namespace FosolHat.Api.Common;

/// <summary>Login checks for every request (JWT) and the per-IP limit on the login endpoints.</summary>
public static class AuthenticationSetup
{
    /// <summary>Rate limit policy for the login endpoints. Used by <c>[EnableRateLimiting]</c> on AuthController.</summary>
    public const string AuthRateLimitPolicy = "auth";

    // Every request with "Authorization: Bearer <token>" is checked here: signature, issuer, audience and expiry.
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwtSettings = configuration.GetSection(IdentitySettings.SectionName).Get<IdentitySettings>()?.Jwt ?? new JwtSettings();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Keep claim names as they are in the token ("sub", "role"), instead of renaming them to long Microsoft URLs.
                options.MapInboundClaims = false;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwtSettings.Issuer,
                    ValidAudience = jwtSettings.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SigningKey)),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = IdentityClaims.UserId,
                    RoleClaimType = IdentityClaims.Role, // makes [Authorize(Roles = ...)] read our "role" claim
                    ClockSkew = TimeSpan.FromSeconds(30), // the default (5 minutes) is too generous for 15-minute tokens
                };
            });

        services.AddAuthorization();
        return services;
    }

    // Per-IP limit on the login endpoints, on top of the per-phone limits in AuthService.
    // It stops one machine from asking codes for thousands of different numbers.
    // NOTE: behind a reverse proxy every request has the proxy's IP. Configure forwarded headers when deploying.
    public static IServiceCollection AddLoginRateLimit(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(AuthRateLimitPolicy, httpContext =>
            {
                var ipAddress = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                return RateLimitPartition.GetFixedWindowLimiter(ipAddress, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 20,
                    Window = TimeSpan.FromMinutes(1),
                });
            });
        });

        return services;
    }
}
