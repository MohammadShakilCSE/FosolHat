using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FosolHat.Modules.Supply;

public static class SupplyModule
{
    public static IServiceCollection AddSupplyModule(this IServiceCollection services, IConfiguration configuration)
    {
        return services;
    }
}