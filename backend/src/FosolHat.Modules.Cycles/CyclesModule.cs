using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FosolHat.Modules.Cycles;

public static class CyclesModule
{
    public static IServiceCollection AddCyclesModule(this IServiceCollection services, IConfiguration configuration)
    {
        return services;
    }
}