using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Application.Common;
using FosolHat.Application.Cycles.Interfaces;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Application.Identity;
using FosolHat.Application.Identity.Interfaces;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Application.Notifications.Interfaces;
using FosolHat.Application.Support.Interfaces;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Application.Settings.Interfaces;
using FosolHat.Application.Supply.Interfaces;
using FosolHat.Infrastructure.Catalog;
using FosolHat.Infrastructure.Cycles;
using FosolHat.Infrastructure.Fulfillment;
using FosolHat.Infrastructure.Identity;
using FosolHat.Infrastructure.Money;
using FosolHat.Infrastructure.Notifications;
using FosolHat.Infrastructure.Support;
using FosolHat.Infrastructure.Ordering;
using FosolHat.Infrastructure.Settings;
using FosolHat.Infrastructure.Supply;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FosolHat.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the database (one DbContext per business area, each in its own schema), the repositories,
    /// and the outside services (JWT, SMS). Called once from Program.cs.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Database");

        // ---------- Catalog ----------
        services.AddDbContext<CatalogDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", CatalogDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        // The unit of work must be the SAME DbContext instance the repositories use in this request,
        // otherwise SaveChangesAsync would save a different (empty) context.
        services.AddScoped<ICatalogUnitOfWork>(provider => provider.GetRequiredService<CatalogDbContext>());
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IPriceListRepository, PriceListRepository>();

        // How other business areas (Ordering) read products and prices.
        services.AddScoped<ICatalogLookup, CatalogLookup>();

        var productImageSection = configuration.GetSection(ProductImageSettings.SectionName);
        ValidateProductImageSettings(productImageSection.Get<ProductImageSettings>() ?? new ProductImageSettings());
        services.Configure<ProductImageSettings>(productImageSection);
        services.AddSingleton<IProductImageStorage, LocalProductImageStorage>();

        // ---------- Cycles ----------
        services.AddDbContext<CyclesDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", CyclesDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<ICyclesUnitOfWork>(provider => provider.GetRequiredService<CyclesDbContext>());
        services.AddScoped<ICycleScheduleRepository, CycleScheduleRepository>();
        services.AddScoped<ICycleRepository, CycleRepository>();

        // How other business areas (Catalog's price lists, Ordering) read cycles.
        services.AddScoped<ICycleLookup, CycleLookup>();

        // Opens and locks cycles every minute (see the switches in CyclesRuntimeSettings).
        services.AddHostedService<CycleJobsBackgroundService>();

        // ---------- Identity ----------
        services.AddDbContext<IdentityDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", IdentityDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IIdentityUnitOfWork>(provider => provider.GetRequiredService<IdentityDbContext>());
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IOtpCodeRepository, OtpCodeRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();

        services.AddScoped<IOrganizationRepository, OrganizationRepository>();

        // How other business areas (Ordering) read organizations.
        services.AddScoped<IOrganizationLookup, OrganizationLookup>();

        // How other business areas (Supply: hub agents; Fulfillment: drivers) read users.
        services.AddScoped<IUserLookup, UserLookup>();

        var identitySection = configuration.GetSection(IdentitySettings.SectionName);
        var identitySettings = identitySection.Get<IdentitySettings>() ?? new IdentitySettings();
        ValidateIdentitySettings(identitySettings);

        services.Configure<IdentitySettings>(identitySection);
        services.AddSingleton<ITokenService, JwtTokenService>();

        // ValidateIdentitySettings has already checked that one of these is configured.
        if (identitySettings.LogOtpCodesInsteadOfSending)
        {
            services.AddSingleton<IOtpSender, LogOtpSender>();
        }

        // ---------- Ordering ----------
        services.AddDbContext<OrderingDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", OrderingDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IOrderingUnitOfWork>(provider => provider.GetRequiredService<OrderingDbContext>());
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IStandingOrderRepository, StandingOrderRepository>();

        // How other business areas (Fulfillment: what to deliver) read orders.
        services.AddScoped<IOrderLookup, OrderLookup>();

        // Locks orders at their cycle's cut-off, every minute.
        services.AddHostedService<OrderJobsBackgroundService>();

        // ---------- Supply ----------
        services.AddDbContext<SupplyDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", SupplyDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<ISupplyUnitOfWork>(provider => provider.GetRequiredService<SupplyDbContext>());
        services.AddScoped<IHubRepository, HubRepository>();
        services.AddScoped<IFarmerRepository, FarmerRepository>();
        services.AddScoped<IAllocationRepository, AllocationRepository>();

        // How other business areas (Fulfillment: packing hubs) read hubs.
        services.AddScoped<IHubLookup, HubLookup>();

        // How other business areas (Money: farmer payouts) read what farmers earned.
        services.AddScoped<IFarmerEarningsLookup, FarmerEarningsLookup>();

        // How other business areas (Notifications: farmers' weekly SMS) read allocations.
        services.AddScoped<IAllocationLookup, AllocationLookup>();

        // ---------- Fulfillment ----------
        services.AddDbContext<FulfillmentDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", FulfillmentDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IFulfillmentUnitOfWork>(provider => provider.GetRequiredService<FulfillmentDbContext>());
        services.AddScoped<IDeliveryRepository, DeliveryRepository>();

        // How other business areas (Money: charging buyers; Notifications: SMS to buyers; Support: complaints) read deliveries.
        services.AddScoped<IDeliveryLookup, DeliveryLookup>();

        // ---------- Money ----------
        services.AddDbContext<MoneyDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", MoneyDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IMoneyUnitOfWork>(provider => provider.GetRequiredService<MoneyDbContext>());
        services.AddScoped<ILedgerRepository, LedgerRepository>();
        services.AddScoped<IPayoutBatchRepository, PayoutBatchRepository>();

        // Charges delivered orders to buyers' wallets, every minute.
        services.AddHostedService<MoneyJobsBackgroundService>();

        // ---------- Notifications ----------
        services.AddDbContext<NotificationsDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", NotificationsDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<INotificationsUnitOfWork>(provider => provider.GetRequiredService<NotificationsDbContext>());
        services.AddScoped<INotificationRepository, NotificationRepository>();

        // No SMS gateway is connected yet: messages are written to the log. Register the gateway's class here instead.
        services.AddSingleton<ISmsSender, LogSmsSender>();

        // Queues delivery SMS and sends the messages that are due, every minute.
        services.AddHostedService<NotificationJobsBackgroundService>();

        // ---------- Support ----------
        services.AddDbContext<SupportDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", SupportDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<ISupportUnitOfWork>(provider => provider.GetRequiredService<SupportDbContext>());
        services.AddScoped<IComplaintRepository, ComplaintRepository>();
        services.Configure<ComplaintPhotoSettings>(configuration.GetSection(ComplaintPhotoSettings.SectionName));
        services.AddSingleton<IComplaintPhotoStorage, LocalComplaintPhotoStorage>();

        // How other business areas (Money: credits; Notifications: SMS to buyers) read resolved complaints.
        services.AddScoped<IComplaintLookup, ComplaintLookup>();

        // ---------- Settings ----------
        services.AddDbContext<SettingsDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", SettingsDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<ISettingsUnitOfWork>(provider => provider.GetRequiredService<SettingsDbContext>());
        services.AddScoped<IAppSettingRepository, AppSettingRepository>();

        return services;
    }

    /// <summary>Creates or updates every table (Development only: production runs migrations as a deploy step).</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SettingsDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<CyclesDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<OrderingDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<SupplyDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<FulfillmentDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<MoneyDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<NotificationsDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<SupportDbContext>().Database.MigrateAsync();
    }

    // Without it, photo URLs would have no host, and the website (on another address) couldn't load them.
    private static void ValidateProductImageSettings(ProductImageSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.PublicBaseUrl))
        {
            throw new InvalidOperationException(
                "ProductImages:PublicBaseUrl must be set to the API's public address, e.g. https://api.fosolhat.com (environment variable ProductImages__PublicBaseUrl).");
        }
    }

    // Fail at startup, not at the first login, when the settings are missing or unsafe.
    private static void ValidateIdentitySettings(IdentitySettings settings)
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
