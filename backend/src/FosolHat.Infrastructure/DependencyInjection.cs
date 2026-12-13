using FosolHat.Application.Catalog.Interfaces;
using FosolHat.Application.Common;
using FosolHat.Application.Cycles.Interfaces;
using FosolHat.Application.Fulfillment.Interfaces;
using FosolHat.Application.Identity;
using FosolHat.Application.Identity.Interfaces;
using FosolHat.Application.Money;
using FosolHat.Application.Money.Interfaces;
using FosolHat.Application.Notifications.Interfaces;
using FosolHat.Application.Support.Interfaces;
using FosolHat.Application.Ordering.Interfaces;
using FosolHat.Application.Settings.Interfaces;
using FosolHat.Application.Supply.Interfaces;
using FosolHat.Infrastructure.Catalog;
using FosolHat.Infrastructure.Common.Images;
using FosolHat.Infrastructure.Common.Sms;
using FosolHat.Infrastructure.Cycles;
using FosolHat.Infrastructure.Fulfillment;
using FosolHat.Infrastructure.Identity;
using FosolHat.Infrastructure.Money;
using FosolHat.Infrastructure.Money.Payments;
using FosolHat.Infrastructure.Notifications;
using FosolHat.Infrastructure.Support;
using FosolHat.Infrastructure.Ordering;
using FosolHat.Infrastructure.Settings;
using FosolHat.Infrastructure.Supply;
using FosolHat.Domain.Money;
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

        // ---------- Uploaded photos (shared: product, complaint, harvest and delivery photos) ----------
        services.AddSingleton<IImageSanitizer, SkiaImageSanitizer>();

        // ---------- SMS gateway (shared: Identity login codes and Notifications messages) ----------
        var smsSection = configuration.GetSection(SmsSettings.SectionName);
        var smsSettings = smsSection.Get<SmsSettings>() ?? new SmsSettings();
        ValidateSmsSettings(smsSettings);
        services.Configure<SmsSettings>(smsSection);

        if (smsSettings.Provider == SmsProviders.BulkSmsBd)
        {
            services.AddHttpClient<ISmsSender, BulkSmsBdSender>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(smsSettings.BulkSmsBd.TimeoutSeconds);
            });
        }
        else
        {
            // "Log": nothing is sent, so a laptop never texts real people.
            services.AddSingleton<ISmsSender, LogSmsSender>();
        }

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

        // Deletes old login codes and long-expired refresh tokens every hour.
        services.AddHostedService<IdentityCleanupBackgroundService>();

        services.AddScoped<IOrganizationRepository, OrganizationRepository>();

        // How other business areas (Ordering) read organizations.
        services.AddScoped<IOrganizationLookup, OrganizationLookup>();

        // How other business areas (Supply: hub agents; Fulfillment: drivers) read users.
        services.AddScoped<IUserLookup, UserLookup>();

        var identitySection = configuration.GetSection(IdentitySettings.SectionName);
        var identitySettings = identitySection.Get<IdentitySettings>() ?? new IdentitySettings();
        ValidateIdentitySettings(identitySettings, smsSettings);

        services.Configure<IdentitySettings>(identitySection);
        services.AddSingleton<ITokenService, JwtTokenService>();

        // ValidateIdentitySettings has already checked that one of these is configured.
        if (identitySettings.LogOtpCodesInsteadOfSending)
        {
            services.AddSingleton<IOtpSender, LogOtpSender>();
        }
        else
        {
            services.AddTransient<IOtpSender, SmsOtpSender>();
        }

        // ---------- Ordering ----------
        services.AddDbContext<OrderingDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", OrderingDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IOrderingUnitOfWork>(provider => provider.GetRequiredService<OrderingDbContext>());
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IStandingOrderRepository, StandingOrderRepository>();
        services.AddScoped<IFarmBoxRepository, FarmBoxRepository>();
        services.AddScoped<IFarmBoxWeekRepository, FarmBoxWeekRepository>();
        services.AddScoped<IFarmBoxSubscriptionRepository, FarmBoxSubscriptionRepository>();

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
        services.Configure<HarvestPhotoSettings>(configuration.GetSection(HarvestPhotoSettings.SectionName));
        services.AddSingleton<IHarvestPhotoStorage, LocalHarvestPhotoStorage>();

        // How other business areas (Fulfillment: packing hubs) read hubs.
        services.AddScoped<IHubLookup, HubLookup>();

        // How other business areas (Money: farmer payouts) read what farmers earned.
        services.AddScoped<IFarmerEarningsLookup, FarmerEarningsLookup>();
        services.AddScoped<IHarvestSourceLookup, HarvestSourceLookup>();

        // How other business areas (Notifications: farmers' weekly SMS) read allocations.
        services.AddScoped<IAllocationLookup, AllocationLookup>();

        // ---------- Fulfillment ----------
        services.AddDbContext<FulfillmentDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", FulfillmentDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IFulfillmentUnitOfWork>(provider => provider.GetRequiredService<FulfillmentDbContext>());
        services.AddScoped<IDeliveryRepository, DeliveryRepository>();
        services.AddScoped<IShipmentRepository, ShipmentRepository>();
        services.Configure<DeliveryPhotoSettings>(configuration.GetSection(DeliveryPhotoSettings.SectionName));
        services.AddSingleton<IDeliveryPhotoStorage, LocalDeliveryPhotoStorage>();

        // How other business areas (Money, Notifications, Support, Ordering: delivery status for buyers) read deliveries.
        services.AddScoped<IDeliveryLookup, DeliveryLookup>();

        // ---------- Money ----------
        services.AddDbContext<MoneyDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", MoneyDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IMoneyUnitOfWork>(provider => provider.GetRequiredService<MoneyDbContext>());
        services.AddScoped<ILedgerRepository, LedgerRepository>();
        services.AddScoped<IPayoutBatchRepository, PayoutBatchRepository>();
        services.AddScoped<IOnlineTopUpRepository, OnlineTopUpRepository>();
        services.AddScoped<ICreditTermsRepository, CreditTermsRepository>();
        services.AddScoped<IInvoiceRepository, InvoiceRepository>();

        // How other business areas (Ordering: the credit limit) read a buyer's terms and balance.
        services.AddScoped<IBuyerCreditLookup, BuyerCreditLookup>();
        services.AddScoped<IInvoiceLookup, InvoiceLookup>();
        services.AddScoped<IWalletLookup, WalletLookup>();

        // Online top-ups: only the providers that aren't "Off" are registered, so buyers see only those.
        services.Configure<OnlinePaymentSettings>(configuration.GetSection(OnlinePaymentSettings.SectionName));
        var paymentSection = configuration.GetSection(PaymentGatewaySettings.SectionName);
        var paymentSettings = paymentSection.Get<PaymentGatewaySettings>() ?? new PaymentGatewaySettings();
        ValidatePaymentSettings(paymentSettings);
        services.Configure<PaymentGatewaySettings>(paymentSection);

        if (paymentSettings.Bkash.Mode == PaymentModes.Fake)
        {
            services.AddSingleton<IPaymentGateway>(new FakePaymentGateway(PaymentProvider.Bkash));
        }
        else if (paymentSettings.Bkash.Mode == PaymentModes.Live)
        {
            services.AddSingleton<BkashTokenStore>();
            services.AddHttpClient<BkashGateway>(client => client.Timeout = TimeSpan.FromSeconds(paymentSettings.Bkash.TimeoutSeconds));
            services.AddTransient<IPaymentGateway>(provider => provider.GetRequiredService<BkashGateway>());
        }

        if (paymentSettings.Nagad.Mode == PaymentModes.Fake)
        {
            services.AddSingleton<IPaymentGateway>(new FakePaymentGateway(PaymentProvider.Nagad));
        }
        else if (paymentSettings.Nagad.Mode == PaymentModes.Live)
        {
            services.AddHttpClient<NagadGateway>(client => client.Timeout = TimeSpan.FromSeconds(paymentSettings.Nagad.TimeoutSeconds));
            services.AddTransient<IPaymentGateway>(provider => provider.GetRequiredService<NagadGateway>());
        }

        // Charges delivered orders to buyers' wallets, every minute.
        services.AddHostedService<MoneyJobsBackgroundService>();

        // ---------- Notifications ----------
        services.AddDbContext<NotificationsDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", NotificationsDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<INotificationsUnitOfWork>(provider => provider.GetRequiredService<NotificationsDbContext>());
        services.AddScoped<INotificationRepository, NotificationRepository>();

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
    private static void ValidateIdentitySettings(IdentitySettings settings, SmsSettings smsSettings)
    {
        if (settings.Jwt.SigningKey.Length < 32)
        {
            throw new InvalidOperationException(
                "Identity:Jwt:SigningKey must be at least 32 characters. Set it in appsettings or the environment variable Identity__Jwt__SigningKey.");
        }

        // With the "Log" provider nobody could ever receive a login code, so nobody could log in.
        if (!settings.LogOtpCodesInsteadOfSending && smsSettings.Provider == SmsProviders.Log)
        {
            throw new InvalidOperationException(
                "No SMS gateway is configured for login codes. Set Sms:Provider to \"BulkSmsBd\" (with Sms:BulkSmsBd:ApiKey and SenderId), " +
                "or, in development only, Identity:LogOtpCodesInsteadOfSending = true.");
        }
    }

    private static void ValidatePaymentSettings(PaymentGatewaySettings settings)
    {
        string[] modes = [PaymentModes.Off, PaymentModes.Fake, PaymentModes.Live];
        if (!modes.Contains(settings.Bkash.Mode) || !modes.Contains(settings.Nagad.Mode))
        {
            throw new InvalidOperationException("Payments:Bkash:Mode and Payments:Nagad:Mode must be \"Off\", \"Fake\" or \"Live\".");
        }

        var bkash = settings.Bkash;
        if (bkash.Mode == PaymentModes.Live
            && (bkash.AppKey == "" || bkash.AppSecret == "" || bkash.Username == "" || bkash.Password == ""))
        {
            throw new InvalidOperationException(
                "Payments:Bkash needs AppKey, AppSecret, Username and Password in Live mode (environment variables Payments__Bkash__AppSecret, ...).");
        }

        var nagad = settings.Nagad;
        if (nagad.Mode == PaymentModes.Live && (nagad.MerchantId == "" || nagad.MerchantPrivateKey == "" || nagad.NagadPublicKey == ""))
        {
            throw new InvalidOperationException(
                "Payments:Nagad needs MerchantId, MerchantPrivateKey and NagadPublicKey in Live mode (environment variables Payments__Nagad__MerchantPrivateKey, ...).");
        }
    }

    private static void ValidateSmsSettings(SmsSettings settings)
    {
        if (settings.Provider == SmsProviders.Log)
        {
            return;
        }

        if (settings.Provider != SmsProviders.BulkSmsBd)
        {
            throw new InvalidOperationException($"Sms:Provider must be \"{SmsProviders.Log}\" or \"{SmsProviders.BulkSmsBd}\".");
        }

        if (string.IsNullOrWhiteSpace(settings.BulkSmsBd.ApiKey) || string.IsNullOrWhiteSpace(settings.BulkSmsBd.SenderId))
        {
            throw new InvalidOperationException(
                "Sms:BulkSmsBd:ApiKey and Sms:BulkSmsBd:SenderId are required. Set the key with the environment variable Sms__BulkSmsBd__ApiKey.");
        }
    }
}
