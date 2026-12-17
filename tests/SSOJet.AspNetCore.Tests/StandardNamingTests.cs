using System.Net;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SSOJet.Management;

namespace SSOJet.AspNetCore.Tests;

/// <summary>Environment variable names, routes and login parameters shared by every SSOJet SDK.</summary>
public class StandardNamingTests
{
    private static IConfiguration Config(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    [Fact]
    public void Default_callback_path_is_auth_callback() =>
        Assert.Equal("/auth/callback", new SSOJetOptions().CallbackPath);

    [Fact]
    public async Task AddSSOJet_reads_the_standard_environment_names()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSSOJet(Config(new()
        {
            ["SSOJET_DOMAIN"] = "auth.example.com",
            ["SSOJET_CLIENT_ID"] = "cid",
            ["SSOJET_CLIENT_SECRET"] = "csecret",
            ["SSOJET_REDIRECT_URI"] = "https://app.example.com/auth/callback",
            ["SSOJET_POST_LOGOUT_REDIRECT_URI"] = "https://app.example.com/bye",
            ["SSOJET_ISSUER"] = "https://auth.example.com/v1/",
        }));
        await using var sp = services.BuildServiceProvider();
        var o = sp.GetRequiredService<IOptions<SSOJetOptions>>().Value;
        Assert.Equal("auth.example.com", o.Domain);
        Assert.Equal("cid", o.ClientId);
        Assert.Equal("csecret", o.ClientSecret);
        Assert.Equal(new Uri("https://app.example.com/auth/callback"), o.RedirectUri);
        Assert.Equal(new Uri("https://app.example.com/bye"), o.PostLogoutRedirectUri);
        Assert.Equal(new Uri("https://auth.example.com/v1/"), o.Issuer);
        var oidc = sp.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(SSOJetDefaults.AuthenticationScheme);
        Assert.Equal("/auth/callback", oidc.CallbackPath);
        Assert.Equal("cid", oidc.ClientId);
    }

    [Fact]
    public async Task Configure_callback_overrides_the_environment()
    {
        var services = new ServiceCollection();
        services.AddSSOJet(
            Config(new() { ["SSOJET_DOMAIN"] = "auth.example.com", ["SSOJET_CLIENT_ID"] = "env", ["SSOJET_CLIENT_SECRET"] = "s" }),
            o => o.ClientId = "code");
        await using var sp = services.BuildServiceProvider();
        Assert.Equal("code", sp.GetRequiredService<IOptions<SSOJetOptions>>().Value.ClientId);
    }

    [Fact]
    public void Standard_configuration_is_validated()
    {
        Assert.Throws<ArgumentException>(() => new SSOJetOptions().ApplyStandardConfiguration(Config(new() { ["SSOJET_REDIRECT_URI"] = "/auth/callback" })));
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddSSOJet((IConfiguration)null!));
        var empty = new SSOJetOptions { Domain = "d.test" }.ApplyStandardConfiguration(Config([]));
        Assert.Equal("d.test", empty.Domain);
        Assert.Null(empty.RedirectUri);

        static void Configure(Action<SSOJetOptions> change) => new ServiceCollection().AddSSOJet(o =>
        {
            o.Domain = "auth.example.com";
            o.ClientId = "c";
            o.ClientSecret = "s";
            change(o);
        });

        Assert.Throws<ArgumentException>(() => Configure(o => o.RedirectUri = new Uri("http://app.example.com/auth/callback")));
        Assert.Throws<ArgumentException>(() => Configure(o => o.RedirectUri = new Uri("https://app.example.com/auth/callback?x=1")));
        Assert.Throws<ArgumentException>(() => Configure(o => o.RedirectUri = new Uri("https://u:p@app.example.com/auth/callback")));
        Assert.Throws<ArgumentException>(() => Configure(o => o.PostLogoutRedirectUri = new Uri("javascript:alert(1)")));
        Assert.Throws<ArgumentException>(() => Configure(o => o.PostLogoutRedirectUri = new Uri("https://app.example.com/#x")));
        Configure(o => o.RedirectUri = new Uri("http://localhost:5000/auth/callback"));
    }

    [Fact]
    public async Task Management_reads_the_standard_environment_names()
    {
        var services = new ServiceCollection();
        services.AddSSOJetManagement(Config(new()
        {
            ["SSOJET_MANAGEMENT_CLIENT_ID"] = "mid",
            ["SSOJET_MANAGEMENT_CLIENT_SECRET"] = "msecret",
        }), o => o.Scope = "read");
        await using var sp = services.BuildServiceProvider();
        var o = sp.GetRequiredService<IOptions<SSOJetManagementOptions>>().Value;
        Assert.Equal("mid", o.ClientId);
        Assert.Equal("msecret", o.ClientSecret);
        Assert.Equal("read", o.Scope);
        Assert.NotNull(sp.GetRequiredService<SSOJetManagementClient>());
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddSSOJetManagement((IConfiguration)null!));
        Assert.Equal("keep", new SSOJetManagementOptions { ClientId = "keep" }.ApplyStandardConfiguration(Config([])).ClientId);
    }

    [Theory]
    [InlineData("connection_id")]
    [InlineData("connection")]
    [InlineData("organization")]
    [InlineData("login_hint")]
    [InlineData("prompt")]
    public async Task Login_forwards_each_allowlisted_parameter(string name)
    {
        await using var app = await TestApp.StartAsync();
        var q = await AuthorizeAsync(app, $"/auth/login?{name}=v1");
        Assert.Equal("v1", q[name]);
    }

    [Fact]
    public async Task Login_drops_unknown_parameters_and_encodes_values()
    {
        await using var app = await TestApp.StartAsync();
        var response = await app.GetAsync(
            "/auth/login?login_hint=" + Uri.EscapeDataString("a b+c@x.test&prompt=none") +
            "&organization=org_1&max_age=0&redirect_uri=https%3A%2F%2Fevil.test%2F&foo=bar&response_type=token");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        var q = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(location.Query).ToDictionary(kv => kv.Key, kv => kv.Value.ToString());
        Assert.Equal("a b+c@x.test&prompt=none", q["login_hint"]);
        Assert.Equal("org_1", q["organization"]);
        Assert.False(q.ContainsKey("prompt"));
        Assert.False(q.ContainsKey("max_age"));
        Assert.False(q.ContainsKey("foo"));
        Assert.Equal("code", q["response_type"]);
        Assert.Equal("https://app.test/auth/callback", q["redirect_uri"]);
        Assert.DoesNotContain("a b", location.Query, StringComparison.Ordinal);
        Assert.DoesNotContain("x.test&prompt", location.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Configured_redirect_uri_is_sent_and_redeemed()
    {
        await using var app = await TestApp.StartAsync(o => o.RedirectUri = new Uri("https://public.example.com/auth/callback"));
        var q = await app.StartLoginAsync();
        Assert.Equal("https://public.example.com/auth/callback", q["redirect_uri"]);
        var code = app.Idp.Authorize(q);
        var callback = await app.CallbackAsync(code, q["state"]);
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal("/private", callback.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Logout_accepts_returnTo_in_the_query()
    {
        await using var app = await TestApp.StartAsync();
        await app.LoginAsync();
        var (field, token) = await app.AntiforgeryAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, "/auth/logout?returnTo=%2Fbye")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { [field] = token }),
        };
        var response = await app.SendAsync(request);
        Assert.Equal("/bye", response.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData(null, "https://app.test/signed-out")]
    [InlineData("https://evil.test/", "https://app.test/signed-out")]
    [InlineData("/next", "/next")]
    public async Task Logout_falls_back_to_the_post_logout_redirect_uri(string? returnTo, string expected)
    {
        await using var app = await TestApp.StartAsync(o => o.PostLogoutRedirectUri = new Uri("https://app.test/signed-out"));
        await app.LoginAsync();
        var (field, token) = await app.AntiforgeryAsync();
        var form = new Dictionary<string, string> { [field] = token };
        if (returnTo is not null)
        {
            form["returnTo"] = returnTo;
        }

        var response = await app.SendAsync(new HttpRequestMessage(HttpMethod.Post, "/auth/logout") { Content = new FormUrlEncodedContent(form) });
        Assert.Equal(expected, response.Headers.Location!.OriginalString);
    }

    private static async Task<Dictionary<string, string>> AuthorizeAsync(TestApp app, string url)
    {
        var response = await app.GetAsync(url);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(response.Headers.Location!.Query)
            .ToDictionary(kv => kv.Key, kv => kv.Value.ToString());
    }
}
