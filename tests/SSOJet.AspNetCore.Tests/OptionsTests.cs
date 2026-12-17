using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace SSOJet.AspNetCore.Tests;

public class OptionsTests
{
    private static SSOJetOptions Valid() => new() { Domain = "auth.example.com", ClientId = "c", ClientSecret = "s" };

    [Theory]
    [InlineData("")]
    [InlineData("https://auth.example.com")]
    [InlineData("auth.example.com/path")]
    [InlineData("user@auth.example.com")]
    [InlineData("auth example.com")]
    public void Invalid_domains_are_refused(string domain)
    {
        var o = Valid();
        o.Domain = domain;
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddSSOJet(x => Copy(o, x)));
    }

    [Fact]
    public void Domain_with_port_is_accepted() => new ServiceCollection().AddSSOJet(x =>
    {
        Copy(Valid(), x);
        x.Domain = "auth.example.com:8443";
    });

    [Fact]
    public void Other_invalid_options_are_refused()
    {
        Assert.Throws<ArgumentException>(() => Configure(o => o.ClientId = ""));
        Assert.Throws<ArgumentException>(() => Configure(o => o.ClientSecret = ""));
        Assert.Throws<ArgumentException>(() => Configure(o => o.Issuer = new Uri("http://auth.example.com/")));
        Assert.Throws<ArgumentException>(() => Configure(o => o.EndSessionEndpoint = new Uri("http://auth.example.com/logout")));
        Assert.Throws<ArgumentException>(() => Configure(o => o.CallbackPath = "signin"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Configure(o => o.ClockSkew = TimeSpan.FromMinutes(10)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Configure(o => o.SessionLifetime = TimeSpan.Zero));
        Assert.Throws<ArgumentException>(() => Configure(o => o.ErrorPath = "https://evil.test/"));
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddSSOJet(null!));
        Assert.Throws<ArgumentNullException>(() => ((IServiceCollection)null!).AddSSOJet(_ => { }));
    }

    [Fact]
    public void ToString_redacts_the_secret()
    {
        var o = Valid();
        o.ClientSecret = "very-secret";
        Assert.DoesNotContain("very-secret", o.ToString());
        Assert.Contains("[REDACTED]", o.ToString());
        Assert.Contains("ClientSecret = ", new SSOJetOptions().ToString());
    }

    [Fact]
    public async Task Handler_options_are_secure()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSSOJet(o =>
        {
            Copy(Valid(), o);
            o.Scopes.Add("offline_access");
            o.Scopes.Add("email");
            o.Scopes.Add(" ");
        });
        await using var sp = services.BuildServiceProvider();

        var oidc = sp.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(SSOJetDefaults.AuthenticationScheme);
        Assert.Equal("code", oidc.ResponseType);
        Assert.True(oidc.UsePkce);
        Assert.True(oidc.RequireHttpsMetadata);
        Assert.False(oidc.SaveTokens);
        Assert.False(oidc.MapInboundClaims);
        Assert.Equal("https://auth.example.com/.well-known/openid-configuration", oidc.MetadataAddress);
        Assert.Equal(["openid", "profile", "email", "offline_access"], oidc.Scope);
        var tvp = oidc.TokenValidationParameters;
        Assert.Equal("https://auth.example.com/", tvp.ValidIssuer);
        Assert.Equal("c", tvp.ValidAudience);
        Assert.Equal(["RS256"], tvp.ValidAlgorithms);
        Assert.True(tvp.RequireSignedTokens && tvp.RequireExpirationTime && tvp.ValidateLifetime && tvp.ValidateIssuer && tvp.ValidateAudience);
        Assert.Equal(TimeSpan.FromMinutes(1), tvp.ClockSkew);
        Assert.True(oidc.ProtocolValidator.RequireNonce);

        var cookie = sp.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(SSOJetDefaults.CookieScheme);
        Assert.Equal("__Host-ssojet", cookie.Cookie.Name);
        Assert.Equal(CookieSecurePolicy.Always, cookie.Cookie.SecurePolicy);
        Assert.Equal(SameSiteMode.Lax, cookie.Cookie.SameSite);
        Assert.True(cookie.Cookie.HttpOnly);
        Assert.Equal(TimeSpan.FromHours(8), cookie.ExpireTimeSpan);

        var auth = sp.GetRequiredService<IOptions<AuthenticationOptions>>().Value;
        Assert.Equal(SSOJetDefaults.CookieScheme, auth.DefaultScheme);
        Assert.Equal(SSOJetDefaults.AuthenticationScheme, auth.DefaultChallengeScheme);
    }

    private static void Configure(Action<SSOJetOptions> change) => new ServiceCollection().AddSSOJet(o =>
    {
        Copy(Valid(), o);
        change(o);
    });

    private static void Copy(SSOJetOptions from, SSOJetOptions to)
    {
        to.Domain = from.Domain;
        to.ClientId = from.ClientId;
        to.ClientSecret = from.ClientSecret;
    }
}
