using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SSOJet.AspNetCore.Tests;

/// <summary>A web app using AddSSOJet, a cookie-aware client and the mock provider.</summary>
public sealed class TestApp : IAsyncDisposable
{
    private readonly WebApplication _app;

    private TestApp(WebApplication app, MockOidcProvider idp)
    {
        _app = app;
        Idp = idp;
        Client = app.GetTestClient();
        Client.BaseAddress = new Uri("https://app.test/");
    }

    public MockOidcProvider Idp { get; }

    public HttpClient Client { get; }

    public Dictionary<string, string> Cookies { get; } = new(StringComparer.Ordinal);

    public List<string> SetCookieHeaders { get; } = [];

    public IServiceProvider Services => _app.Services;

    public static async Task<TestApp> StartAsync(Action<SSOJetOptions>? configure = null, MockOidcProvider? idp = null)
    {
        idp ??= await MockOidcProvider.StartAsync();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        if (Environment.GetEnvironmentVariable("SSOJET_TEST_LOGS") == "1")
        {
            builder.Logging.AddConsole().SetMinimumLevel(LogLevel.Information);
        }

        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddSSOJet(o =>
        {
            o.Domain = "idp.test";
            o.ClientId = MockOidcProvider.ClientId;
            o.ClientSecret = MockOidcProvider.ClientSecret;
            configure?.Invoke(o);
        });
        builder.Services.Configure<OpenIdConnectOptions>(SSOJetDefaults.AuthenticationScheme, o => o.BackchannelHttpHandler = idp.Handler);
        builder.Services.AddAuthorization();

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapSSOJetEndpoints();
        app.MapGet("/private", (ClaimsPrincipal user) => $"{user.Identity!.Name}|{user.FindFirst("sub")?.Value}|{user.FindFirst("email")?.Value}")
            .RequireAuthorization();
        app.MapGet("/antiforgery", (HttpContext ctx, IAntiforgery af) =>
        {
            var tokens = af.GetAndStoreTokens(ctx);
            return Results.Json(new Dictionary<string, string?> { ["field"] = tokens.FormFieldName, ["token"] = tokens.RequestToken });
        });
        await app.StartAsync();
        return new TestApp(app, idp);
    }

    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        if (Cookies.Count > 0)
        {
            request.Headers.Add("Cookie", string.Join("; ", Cookies.Select(c => $"{c.Key}={c.Value}")));
        }

        var response = await Client.SendAsync(request, TestContext.Current.CancellationToken);
        if (response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            foreach (var header in values)
            {
                SetCookieHeaders.Add(header);
                var pair = header.Split(';')[0];
                var eq = pair.IndexOf('=', StringComparison.Ordinal);
                var name = pair[..eq];
                var value = pair[(eq + 1)..];
                var expired = header.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase);
                if (expired || value.Length == 0)
                {
                    Cookies.Remove(name);
                }
                else
                {
                    Cookies[name] = value;
                }
            }
        }

        return response;
    }

    public Task<HttpResponseMessage> GetAsync(string url) => SendAsync(new HttpRequestMessage(HttpMethod.Get, url));

    /// <summary>Starts a login and returns the authorization request's parameters.</summary>
    public async Task<Dictionary<string, string>> StartLoginAsync(string returnUrl = "/private")
    {
        var response = await GetAsync("/auth/login?returnUrl=" + Uri.EscapeDataString(returnUrl));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.Equal("https://idp.test/authorize", location.GetLeftPart(UriPartial.Path));
        return QueryHelpers.ParseQuery(location.Query).ToDictionary(kv => kv.Key, kv => kv.Value.ToString());
    }

    /// <summary>Returns from the provider to the callback.</summary>
    public Task<HttpResponseMessage> CallbackAsync(string code, string state) =>
        GetAsync($"/signin-ssojet?code={Uri.EscapeDataString(code)}&state={Uri.EscapeDataString(state)}");

    /// <summary>Runs a full login; returns the callback response.</summary>
    public async Task<HttpResponseMessage> LoginAsync(string returnUrl = "/private")
    {
        var authorize = await StartLoginAsync(returnUrl);
        var code = Idp.Authorize(authorize);
        return await CallbackAsync(code, authorize["state"]);
    }

    public async Task<(string Field, string Token)> AntiforgeryAsync()
    {
        var response = await GetAsync("/antiforgery");
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return (doc.RootElement.GetProperty("field").GetString()!, doc.RootElement.GetProperty("token").GetString()!);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
        await Idp.DisposeAsync();
    }
}
