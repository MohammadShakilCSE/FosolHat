using System.Text;
using System.Threading.RateLimiting;
using FosolHat.Application.Identity;
using FosolHat.Application.Identity.Services;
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

                // A valid signature only proves the token was true when it was made. Also check the user as they are
                // now, so a blocked user or one whose role changed is turned away at once (401: the apps treat it as logged
                // out; a blocked user can't log in again, and a user with a new role logs in and gets that role).
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = CheckUserIsStillCurrentAsync,
                };
            });

        services.AddAuthorization();
        return services;
    }

    private static async Task CheckUserIsStillCurrentAsync(TokenValidatedContext context)
    {
        var userIdText = context.Principal?.FindFirst(IdentityClaims.UserId)?.Value;
        var role = context.Principal?.FindFirst(IdentityClaims.Role)?.Value;

        if (!Guid.TryParse(userIdText, out var userId) || role == null)
        {
            context.Fail("The token has no user id or role.");
            return;
        }

        var authService = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
        var isCurrent = await authService.IsAccessTokenUserCurrentAsync(userId, role, context.HttpContext.RequestAborted);
        if (!isCurrent)
        {
            context.Fail("The user was blocked or their role changed since the token was made.");
        }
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
