using EgxSharp.Providers;
using EgxSharp.Providers.Files;
using Microsoft.Extensions.DependencyInjection;

namespace EgxSharp;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers <see cref="EgxClient"/> over a local data folder (CSV/JSON).</summary>
    public static IServiceCollection AddEgxSharpFromFolder(this IServiceCollection services, string dataDirectory)
    {
        var source = new FileDataSource(dataDirectory);
        services.AddSingleton(source);
        services.AddSingleton<ISecurityCatalog>(source);
        services.AddSingleton<IPriceProvider>(source);
        services.AddSingleton<IIndexProvider>(source);
        services.AddSingleton<ICorporateActionProvider>(source);
        services.AddSingleton<IFundamentalsProvider>(source);
        services.AddSingleton<IDisclosureProvider>(source);
        services.AddSingleton<IMarketCalendar>(source);
        services.AddSingleton<EgxClient>();
        return services;
    }
}
