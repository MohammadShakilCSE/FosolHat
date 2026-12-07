using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FosolHat.Modules.Money;

public static class MoneyModule
{
    public static IServiceCollection AddMoneyModule(this IServiceCollection services, IConfiguration configuration)
    {
        return services;
    }
}