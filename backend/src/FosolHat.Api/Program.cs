using FosolHat.Api;
using FosolHat.Modules.Identity;
using FosolHat.Modules.Catalog;
using FosolHat.Modules.Cycles;
using FosolHat.Modules.Ordering;
using FosolHat.Modules.Supply;
using FosolHat.Modules.Fulfillment;
using FosolHat.Modules.Money;
using FosolHat.Modules.Notifications;
using FosolHat.Modules.Support;

var builder = WebApplication.CreateBuilder(args);

// Controllers live inside the module projects, so tell ASP.NET Core where to find them.
System.Reflection.Assembly[] moduleAssemblies =
[
    typeof(IdentityModule).Assembly,
    typeof(CatalogModule).Assembly,
    typeof(CyclesModule).Assembly,
    typeof(OrderingModule).Assembly,
    typeof(SupplyModule).Assembly,
    typeof(FulfillmentModule).Assembly,
    typeof(MoneyModule).Assembly,
    typeof(NotificationsModule).Assembly,
    typeof(SupportModule).Assembly,
];

var mvc = builder.Services.AddControllers();
foreach (var assembly in moduleAssemblies)
{
    mvc.AddApplicationPart(assembly);
}

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<AppExceptionHandler>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddCatalogModule(builder.Configuration);
builder.Services.AddCyclesModule(builder.Configuration);
builder.Services.AddOrderingModule(builder.Configuration);
builder.Services.AddSupplyModule(builder.Configuration);
builder.Services.AddFulfillmentModule(builder.Configuration);
builder.Services.AddMoneyModule(builder.Configuration);
builder.Services.AddNotificationsModule(builder.Configuration);
builder.Services.AddSupportModule(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapGet("/health", () => Results.Ok());
app.MapControllers();

app.Run();