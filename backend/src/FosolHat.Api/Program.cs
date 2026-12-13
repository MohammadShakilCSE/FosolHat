using System.Text.Json.Serialization;
using FosolHat.Api.Common;
using FosolHat.Application;
using FosolHat.Application.Common;
using FosolHat.Infrastructure;
using FosolHat.Infrastructure.Catalog;
using Microsoft.Extensions.FileProviders;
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

    builder.Services.AddControllers()
        .AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions));

    // The OpenAPI document reads these options, not the controller ones above, so both must match.
    // Otherwise the generated TypeScript client would expect enums as numbers.
    builder.Services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));

    builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<AppExceptionHandler>();
    builder.Services.AddSingleton(TimeProvider.System);

    // Lets services ask "who is calling?" through ICurrentUser, without knowing about HTTP.
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

    // The layers: Application = use cases (services), Infrastructure = database and outside services.
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);

    builder.Services.AddJwtAuthentication(builder.Configuration);
    builder.Services.AddLoginRateLimit();
    builder.Services.AddReverseProxySupport(builder.Configuration);

    var app = builder.Build();

    if (app.Environment.IsDevelopment())
    {
        // Create or update the local database tables on startup.
        await app.Services.MigrateDatabaseAsync();

        app.MapOpenApi();              // /openapi/v1.json
        app.MapScalarApiReference();   // /scalar: try the API in the browser
    }

    // One log line per HTTP request: method, path, status code and duration.
    // First, so the request log and the rate limit see the visitor's real address, not the proxy's.
    app.UseForwardedHeaders();
    app.WarnIfNoTrustedProxy();

    app.UseSerilogRequestLogging();

    app.UseExceptionHandler();
    app.UseStatusCodePages();

    // Order matters: first find out WHO is calling (token), then check what they MAY do (roles), then the per-IP limits.
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseRateLimiter();

    // Product photos saved by LocalProductImageStorage, served as plain files (no login needed: they are public).
    var productImages = builder.Configuration.GetSection(ProductImageSettings.SectionName).Get<ProductImageSettings>()
        ?? new ProductImageSettings();
    var productImageFolder = productImages.GetFullFolderPath(app.Environment.ContentRootPath);
    Directory.CreateDirectory(productImageFolder);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(productImageFolder),
        RequestPath = productImages.RequestPath,
        OnPrepareResponse = context =>
        {
            // Every upload gets a new file name, so a photo never changes: browsers may keep it for a year.
            context.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            // The browser must treat the file as the image type we say it is, never guess something else.
            context.Context.Response.Headers.XContentTypeOptions = "nosniff";
        },
    });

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

static void ConfigureJson(System.Text.Json.JsonSerializerOptions options)
{
    // Send and receive enums as text ("Kg"), not numbers (0).
    options.Converters.Add(new JsonStringEnumConverter());

    // Numbers must be JSON numbers: 5, not "5". (The ASP.NET Core default also accepts "5",
    // which makes every integer "number or string" in the generated TypeScript client.)
    options.NumberHandling = JsonNumberHandling.Strict;
}
