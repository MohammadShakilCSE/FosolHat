using System.Text.Json.Serialization;
using FosolHat.Api;
using FosolHat.Modules.Catalog;
using FosolHat.Modules.Catalog.Data;
using FosolHat.Modules.Cycles;
using FosolHat.Modules.Fulfillment;
using FosolHat.Modules.Identity;
using FosolHat.Modules.Identity.Data;
using FosolHat.Modules.Money;
using FosolHat.Modules.Notifications;
using FosolHat.Modules.Ordering;
using FosolHat.Modules.Settings;
using FosolHat.Modules.Settings.Data;
using FosolHat.Modules.Supply;
using FosolHat.Modules.Support;
using FosolHat.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Serilog;

// A simple logger that works before appsettings are loaded, so even a crash during startup is written to a file.
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/errors/fosolhat-errors-.log", restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Error, rollingInterval: RollingInterval.Day)
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Replace the startup logger with the full one configured in appsettings.json ("Serilog" section).
    builder.Services.AddSerilog((services, loggerConfiguration) => loggerConfiguration
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services));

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
        typeof(SettingsModule).Assembly,
    ];

    var mvc = builder.Services.AddControllers()
        .AddJsonOptions(options =>
        {
            // Send and receive enums as text ("Kg"), not numbers (0).
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        });

    foreach (var assembly in moduleAssemblies)
    {
        mvc.AddApplicationPart(assembly);
    }

    builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<AppExceptionHandler>();
    builder.Services.AddSingleton(TimeProvider.System);

    // Lets services ask "who is calling?" through ICurrentUser, without knowing about HTTP.
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

    builder.Services.AddIdentityModule(builder.Configuration);
    builder.Services.AddCatalogModule(builder.Configuration);
    builder.Services.AddCyclesModule(builder.Configuration);
    builder.Services.AddOrderingModule(builder.Configuration);
    builder.Services.AddSupplyModule(builder.Configuration);
    builder.Services.AddFulfillmentModule(builder.Configuration);
    builder.Services.AddMoneyModule(builder.Configuration);
    builder.Services.AddNotificationsModule(builder.Configuration);
    builder.Services.AddSupportModule(builder.Configuration);
    builder.Services.AddSettingsModule(builder.Configuration);

    var app = builder.Build();

    if (app.Environment.IsDevelopment())
    {
        // Create or update the local database tables on startup.
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<SettingsDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();

        app.MapOpenApi();              // /openapi/v1.json
        app.MapScalarApiReference();   // /scalar: try the API in the browser
    }

    // One log line per HTTP request: method, path, status code and duration.
    app.UseSerilogRequestLogging();

    app.UseExceptionHandler();
    app.UseStatusCodePages();

    // Order matters: first find out WHO is calling (token), then check what they MAY do (roles), then the per-IP limits.
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseRateLimiter();

    app.MapGet("/health", () => Results.Ok());
    app.MapControllers();

    app.Run();
}
// HostAbortedException is how "dotnet ef" stops the app after reading the DbContext. It is not an error.
catch (Exception exception) when (exception is not HostAbortedException)
{
    Log.Fatal(exception, "The API stopped because of an unexpected error during startup");

    // A non-zero exit code tells Docker or the server that the app failed, so it can restart it or alert someone.
    Environment.ExitCode = 1;
}
finally
{
    // Write any log lines still waiting in memory before the process exits.
    Log.CloseAndFlush();
}
