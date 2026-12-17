using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using SSOJet.AspNetCore;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers SSOJet sign-in.</summary>
public static class SSOJetServiceCollectionExtensions
{
    /// <summary>
    /// Adds SSOJet sign-in: a cookie session (<see cref="SSOJetDefaults.CookieScheme"/>, the default
    /// scheme) and the OpenID Connect handler (<see cref="SSOJetDefaults.AuthenticationScheme"/>, the
    /// default challenge scheme) configured for SSOJet. Map the login and logout endpoints with
    /// <c>app.MapSSOJetEndpoints()</c>.
    /// </summary>
    /// <returns>The <see cref="AuthenticationBuilder"/>, to add more schemes.</returns>
    public static AuthenticationBuilder AddSSOJet(this IServiceCollection services, Action<SSOJetOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new SSOJetOptions();
        configure(options);
        options.Validate();

        services.TryAddSingleton(Options.Options.Create(options));
        services.AddAntiforgery(a => a.Cookie.SecurePolicy = CookieSecurePolicy.Always);

        var builder = services
            .AddAuthentication(o =>
            {
                o.DefaultScheme = SSOJetDefaults.CookieScheme;
                o.DefaultChallengeScheme = SSOJetDefaults.AuthenticationScheme;
            })
            .AddCookie(SSOJetDefaults.CookieScheme, cookie => ConfigureCookie(cookie, options))
            .AddOpenIdConnect(SSOJetDefaults.AuthenticationScheme, SSOJetDefaults.DisplayName, oidc => ConfigureOpenIdConnect(oidc, options));

        // Runs after the handler's own post-configuration, which creates the backchannel.
        services.AddSingleton<IPostConfigureOptions<OpenIdConnectOptions>>(new IssuerCheckingPostConfigure(options));
        return builder;
    }

    /// <summary>
    /// Adds SSOJet sign-in configured from the standard SSOJet settings in
    /// <paramref name="configuration"/>, which in ASP.NET Core includes environment variables:
    /// <c>SSOJET_DOMAIN</c>, <c>SSOJET_CLIENT_ID</c>, <c>SSOJET_CLIENT_SECRET</c> and, when set,
    /// <c>SSOJET_REDIRECT_URI</c>, <c>SSOJET_POST_LOGOUT_REDIRECT_URI</c> and <c>SSOJET_ISSUER</c>.
    /// <paramref name="configure"/> runs afterwards and can override any of them.
    /// </summary>
    /// <returns>The <see cref="AuthenticationBuilder"/>, to add more schemes.</returns>
    public static AuthenticationBuilder AddSSOJet(this IServiceCollection services, IConfiguration configuration, Action<SSOJetOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return services.AddSSOJet(options =>
        {
            options.ApplyStandardConfiguration(configuration);
            configure?.Invoke(options);
        });
    }

    private static void ConfigureCookie(CookieAuthenticationOptions cookie, SSOJetOptions options)
    {
        cookie.Cookie.Name = options.CookieName;
        cookie.Cookie.HttpOnly = true;
        cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        cookie.Cookie.SameSite = SameSiteMode.Lax;
        cookie.Cookie.Path = "/";
        cookie.Cookie.IsEssential = true;
        cookie.ExpireTimeSpan = options.SessionLifetime;
        cookie.SlidingExpiration = true;
        // The ticket is protected by ASP.NET Core Data Protection (authenticated encryption).
        // Persist and share the key ring when running several instances.
    }

    internal static void ConfigureOpenIdConnect(OpenIdConnectOptions oidc, SSOJetOptions options)
    {
        var issuer = options.ExpectedIssuer.AbsoluteUri;
        oidc.Authority = issuer.TrimEnd('/');
        oidc.MetadataAddress = options.MetadataAddress.AbsoluteUri;
        oidc.RequireHttpsMetadata = true;
        oidc.ClientId = options.ClientId;
        oidc.ClientSecret = options.ClientSecret;
        oidc.CallbackPath = options.CallbackPath;
        oidc.SignInScheme = SSOJetDefaults.CookieScheme;
        oidc.SignOutScheme = SSOJetDefaults.CookieScheme;

        // Authorization code flow with PKCE (S256). The response comes back as a query so the
        // correlation and nonce cookies can stay SameSite=Lax.
        oidc.ResponseType = OpenIdConnectResponseType.Code;
        oidc.ResponseMode = OpenIdConnectResponseMode.Query;
        oidc.UsePkce = true;
        oidc.ProtocolValidator.RequireNonce = true;
        // State is validated by the handler itself (data-protected, bound to the correlation
        // cookie), not by the protocol validator.
        oidc.ProtocolValidator.RequireSub = true;

        oidc.Scope.Clear();
        oidc.Scope.Add(OpenIdConnectScope.OpenId);
        foreach (var scope in options.Scopes.Where(s => !string.IsNullOrWhiteSpace(s)))
        {
            if (!oidc.Scope.Contains(scope))
            {
                oidc.Scope.Add(scope);
            }
        }

        oidc.SaveTokens = options.SaveTokens;
        oidc.GetClaimsFromUserInfoEndpoint = options.GetClaimsFromUserInfoEndpoint;
        oidc.MapInboundClaims = false;
        oidc.UseTokenLifetime = false;
        oidc.DisableTelemetry = true;

        oidc.CorrelationCookie.SameSite = SameSiteMode.Lax;
        oidc.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
        oidc.CorrelationCookie.HttpOnly = true;
        oidc.NonceCookie.SameSite = SameSiteMode.Lax;
        oidc.NonceCookie.SecurePolicy = CookieSecurePolicy.Always;
        oidc.NonceCookie.HttpOnly = true;

        oidc.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = options.ClientId,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            RequireSignedTokens = true,
            ValidateIssuerSigningKey = true,
            RequireExpirationTime = true,
            ValidateLifetime = true,
            ClockSkew = options.ClockSkew,
            NameClaimType = "name",
            RoleClaimType = "roles",
        };

        // Refetch the signing keys when a token names an unknown key, at most once per interval.
        oidc.RefreshOnIssuerKeyNotFound = true;
        oidc.RefreshInterval = TimeSpan.FromMinutes(5);
        oidc.AutomaticRefreshInterval = TimeSpan.FromHours(12);

        oidc.Events = new OpenIdConnectEvents
        {
            OnRedirectToIdentityProvider = context =>
            {
                if (options.RedirectUri is { } redirectUri)
                {
                    context.ProtocolMessage.RedirectUri = redirectUri.AbsoluteUri;
                }

                // Only the allowlisted login parameters set by the login endpoint, never anything else.
                foreach (var name in SSOJetDefaults.ForwardedLoginParameters)
                {
                    if (context.Properties.GetParameter<string>(name) is { Length: > 0 } value)
                    {
                        context.ProtocolMessage.SetParameter(name, value);
                    }
                }

                return Task.CompletedTask;
            },
            OnTokenValidated = context =>
            {
                var token = context.SecurityToken;

                // The handler does not require a signature on an ID token received from the token
                // endpoint. SSOJet always signs with RS256: refuse anything else, including "none".
                if (token is null || token.Header.Alg != SecurityAlgorithms.RsaSha256 || string.IsNullOrEmpty(token.RawSignature))
                {
                    context.Fail("The ID token is not signed with RS256.");
                    return Task.CompletedTask;
                }

                // iat is required by OpenID Connect Core 3.1.3.7.
                if (!token.Payload.ContainsKey(JwtRegisteredClaimNames.Iat))
                {
                    context.Fail("The ID token has no iat claim.");
                }

                return Task.CompletedTask;
            },
            OnRemoteFailure = context =>
            {
                context.HandleResponse();
                if (options.ErrorPath is { } errorPath)
                {
                    context.Response.Redirect(errorPath);
                }
                else
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                }

                // The failure's details are logged by the handler; none reach the browser.
                return Task.CompletedTask;
            },
            OnRedirectToIdentityProviderForSignOut = context =>
            {
                if (options.EndSessionEndpoint is { } endSession)
                {
                    context.ProtocolMessage.IssuerAddress = endSession.AbsoluteUri;
                }

                return Task.CompletedTask;
            },
        };
    }
}
