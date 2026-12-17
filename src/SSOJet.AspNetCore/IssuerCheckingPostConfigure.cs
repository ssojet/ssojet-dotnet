using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace SSOJet.AspNetCore;

/// <summary>
/// Replaces the handler's configuration manager with one that refuses a discovery document whose
/// <c>issuer</c> is not the expected one (OpenID Connect Discovery 4.3).
/// </summary>
internal sealed class IssuerCheckingPostConfigure(SSOJetOptions options) : IPostConfigureOptions<OpenIdConnectOptions>
{
    public void PostConfigure(string? name, OpenIdConnectOptions oidc)
    {
        if (name != SSOJetDefaults.AuthenticationScheme || oidc.Configuration is not null || oidc.Backchannel is null)
        {
            return;
        }

        oidc.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
            oidc.MetadataAddress,
            new IssuerCheckingRetriever(options.ExpectedIssuer.AbsoluteUri),
            new HttpDocumentRetriever(oidc.Backchannel) { RequireHttps = oidc.RequireHttpsMetadata })
        {
            RefreshInterval = oidc.RefreshInterval,
            AutomaticRefreshInterval = oidc.AutomaticRefreshInterval,
        };
    }
}

internal sealed class IssuerCheckingRetriever(string expectedIssuer) : IConfigurationRetriever<OpenIdConnectConfiguration>
{
    public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(string address, IDocumentRetriever retriever, CancellationToken cancel)
    {
        var configuration = await OpenIdConnectConfigurationRetriever.GetAsync(address, retriever, cancel).ConfigureAwait(false);
        if (!string.Equals(configuration.Issuer, expectedIssuer, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"SSOJet: the discovery document declares issuer '{configuration.Issuer}', expected '{expectedIssuer}'. Set SSOJetOptions.Issuer if your project uses another issuer.");
        }

        if (configuration.SigningKeys.Count == 0)
        {
            throw new InvalidOperationException("SSOJet: the discovery document's JWKS has no signing keys.");
        }

        return configuration;
    }
}
