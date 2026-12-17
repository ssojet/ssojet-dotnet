using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SSOJet.Management;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers <see cref="SSOJetManagementClient"/>.</summary>
public static class SSOJetManagementServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="SSOJetManagementClient"/> as a singleton that takes its
    /// <see cref="HttpClient"/> from <see cref="IHttpClientFactory"/>. Returns the
    /// <see cref="IHttpClientBuilder"/> so you can add handlers, a proxy or resilience.
    /// </summary>
    public static IHttpClientBuilder AddSSOJetManagement(this IServiceCollection services, Action<SSOJetManagementOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        services.AddOptions<SSOJetManagementOptions>().Configure(configure);
        services.TryAddSingleton(sp => new SSOJetManagementClient(
            sp.GetRequiredService<IHttpClientFactory>(),
            sp.GetRequiredService<IOptions<SSOJetManagementOptions>>()));
        return services.AddHttpClient(SSOJetManagementClient.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(30));
    }
}
