using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FosolHat.Modules.Ordering;

public static class OrderingModule
{
    public static IServiceCollection AddOrderingModule(this IServiceCollection services, IConfiguration configuration)
    {
        return services;
    }
}
