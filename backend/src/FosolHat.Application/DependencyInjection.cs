using FosolHat.Application.Catalog.Services;
using FosolHat.Application.Common.Settings;
using FosolHat.Application.Cycles;
using FosolHat.Application.Cycles.Services;
using FosolHat.Application.Identity;
using FosolHat.Application.Identity.Services;
using FosolHat.Application.Money.Services;
using FosolHat.Application.Notifications;
using FosolHat.Application.Notifications.Services;
using FosolHat.Application.Support.Services;
using FosolHat.Application.Ordering;
using FosolHat.Application.Ordering.Services;
using FosolHat.Application.Fulfillment;
using FosolHat.Application.Fulfillment.Services;
using FosolHat.Application.Supply.Services;
using FosolHat.Application.Settings.Services;
using Microsoft.Extensions.DependencyInjection;

namespace FosolHat.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use cases (services) of every business area. Called once from Program.cs.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Catalog
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<ICatalogService, CatalogService>();
        services.AddScoped<IPriceListService, PriceListService>();

        // Cycles
        services.AddScoped<ICycleScheduleService, CycleScheduleService>();
        services.AddScoped<ICycleService, CycleService>();
        services.AddScoped<ICycleJobService, CycleJobService>();
        AddRuntimeSettings(services, CyclesRuntimeSettings.All);

        // Identity
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IIdentityCleanupService, IdentityCleanupService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddScoped<IOrganizationService, OrganizationService>();
        services.AddScoped<IOrganizationAdminService, OrganizationAdminService>();
        AddRuntimeSettings(services, IdentityRuntimeSettings.All);

        // Ordering
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IAdminOrderService, AdminOrderService>();
        services.AddScoped<IOrderJobService, OrderJobService>();
        services.AddScoped<UndeliveredOrders>();
        services.AddScoped<IStandingOrderService, StandingOrderService>();
        services.AddScoped<IFarmBoxService, FarmBoxService>();
        services.AddScoped<IAdminFarmBoxService, AdminFarmBoxService>();
        AddRuntimeSettings(services, OrderingRuntimeSettings.All);

        // Supply
        services.AddScoped<IHubService, HubService>();
        services.AddScoped<IFarmerService, FarmerService>();
        services.AddScoped<IFieldService, FieldService>();
        services.AddScoped<IAllocationService, AllocationService>();
        // A helper class shared by the two services above, not a boundary: no interface needed.
        services.AddScoped<AllocationDtoBuilder>();
        services.AddScoped<HarvestPhotos>();
        services.AddScoped<FarmerCrops>();

        // Fulfillment
        services.AddScoped<IDeliveryService, DeliveryService>();
        services.AddScoped<IPackingService, PackingService>();
        services.AddScoped<IDriverService, DriverService>();
        services.AddScoped<IShipmentService, ShipmentService>();
        services.AddScoped<IFieldLoadingService, FieldLoadingService>();
        services.AddScoped<ITraceabilityService, TraceabilityService>();
        // Helper classes shared by the services above, not a boundary: no interface needed.
        services.AddScoped<DeliveryDtoBuilder>();
        services.AddScoped<ShipmentDtoBuilder>();
        services.AddScoped<DeliveryPhotos>();
        AddRuntimeSettings(services, FulfillmentRuntimeSettings.All);

        // Money
        services.AddScoped<IWalletService, WalletService>();
        services.AddScoped<IAdminWalletService, AdminWalletService>();
        services.AddScoped<IPayoutService, PayoutService>();
        services.AddScoped<IMoneyJobService, MoneyJobService>();
        services.AddScoped<IOnlineTopUpService, OnlineTopUpService>();
        services.AddScoped<IOnlineTopUpJobService, OnlineTopUpJobService>();
        services.AddScoped<IAdminOnlineTopUpService, AdminOnlineTopUpService>();
        services.AddScoped<IAdminCreditTermsService, AdminCreditTermsService>();
        services.AddScoped<IInvoiceService, InvoiceService>();
        services.AddScoped<IAdminInvoiceService, AdminInvoiceService>();
        services.AddScoped<IAgedDebtService, AgedDebtService>();
        services.AddScoped<ICycleReportService, CycleReportService>();
        services.AddScoped<IInvoiceJobService, InvoiceJobService>();
        // Shared by the buyer's return page and the job: asks bKash/Nagad what happened and books the money.
        services.AddScoped<OnlineTopUpChecker>();
        // A helper class shared by the two wallet services, not a boundary: no interface needed.
        services.AddScoped<WalletDtoBuilder>();

        // Notifications
        services.AddScoped<INotificationJobService, NotificationJobService>();
        services.AddScoped<IAdminNotificationService, AdminNotificationService>();
        AddRuntimeSettings(services, NotificationsRuntimeSettings.All);

        // Support
        services.AddScoped<IComplaintService, ComplaintService>();
        services.AddScoped<IAdminComplaintService, AdminComplaintService>();
        services.AddScoped<IComplaintReportService, ComplaintReportService>();
        // A helper class shared by the two complaint services, not a boundary: no interface needed.
        services.AddScoped<ComplaintPhotoReader>();

        // Settings
        services.AddMemoryCache();
        services.AddScoped<IAppSettings, AppSettingsReader>();
        services.AddScoped<ISettingsAdminService, SettingsAdminService>();

        return services;
    }

    // Makes a business area's runtime settings appear in /admin/settings.
    private static void AddRuntimeSettings(IServiceCollection services, IEnumerable<SettingDefinition> settings)
    {
        foreach (var setting in settings)
        {
            services.AddSingleton(setting);
        }
    }
}
