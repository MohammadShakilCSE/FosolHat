using System.Text;
using System.Threading.RateLimiting;
using FosolHat.Contracts.Settings;
using FosolHat.Modules.Identity.Data;
using FosolHat.Modules.Identity.Repositories;
using FosolHat.Modules.Identity.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace FosolHat.Modules.Identity;

public static class IdentityModule
{
    /// <summary>Rate limit policy for the login endpoints. Used by <c>[EnableRateLimiting]</c> on AuthController.</summary>
    public const string AuthRateLimitPolicy = "auth";

    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        var settingsSection = configuration.GetSection(IdentitySettings.SectionName);
        var settings = settingsSection.Get<IdentitySettings>() ?? new IdentitySettings();
        ValidateSettings(settings);

        services.Configure<IdentitySettings>(settingsSection);

        services.AddDbContext<IdentityDbContext>(options => options
            .UseNpgsql(
                configuration.GetConnectionString("Database"),
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", IdentityDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        // The unit of work must be the SAME DbContext instance the repositories use in this request,
        // otherwise SaveChangesAsync would save a different (empty) context.
        services.AddScoped<IIdentityUnitOfWork>(provider => provider.GetRequiredService<IdentityDbContext>());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IOtpCodeRepository, OtpCodeRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        // Makes Identity's runtime settings appear in /admin/settings (Settings module).
        foreach (var setting in IdentityRuntimeSettings.All)
        {
            services.AddSingleton<SettingDefinition>(setting);
        }

        // ValidateSettings has already checked that one of these is configured.
        if (settings.LogOtpCodesInsteadOfSending)
        {
            services.AddSingleton<IOtpSender, LogOtpSender>();
        }

        AddJwtAuthentication(services, settings.Jwt);
        AddLoginRateLimit(services);

        return services;
    }

    // Every request with "Authorization: Bearer <token>" is checked here: signature, issuer, audience and expiry.
    private static void AddJwtAuthentication(IServiceCollection services, JwtSettings jwtSettings)
    {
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
    }

    // Per-IP limit on the login endpoints, on top of the per-phone limits in AuthService.
    // It stops one machine from asking codes for thousands of different numbers.
    // NOTE: behind a reverse proxy every request has the proxy's IP. Configure forwarded headers when deploying.
    private static void AddLoginRateLimit(IServiceCollection services)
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
    }

    // Fail at startup, not at the first login, when the settings are missing or unsafe.
    private static void ValidateSettings(IdentitySettings settings)
    {
        if (settings.Jwt.SigningKey.Length < 32)
        {
            throw new InvalidOperationException(
                "Identity:Jwt:SigningKey must be at least 32 characters. Set it in appsettings or the environment variable Identity__Jwt__SigningKey.");
        }

        if (!settings.LogOtpCodesInsteadOfSending)
        {
            throw new InvalidOperationException(
                "No SMS sender is configured for login codes. Until an SMS gateway is added, only development can run (Identity:LogOtpCodesInsteadOfSending = true).");
        }
    }
}
