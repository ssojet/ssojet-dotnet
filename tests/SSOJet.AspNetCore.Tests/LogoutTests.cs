using System.Net;

namespace SSOJet.AspNetCore.Tests;

public class LogoutTests
{
    private static async Task<HttpResponseMessage> PostLogoutAsync(TestApp app, string? token, string? field, string? returnUrl = null, Action<HttpRequestMessage>? headers = null)
    {
        var form = new Dictionary<string, string>();
        if (token is not null)
        {
            form[field!] = token;
        }

        if (returnUrl is not null)
        {
            form["returnUrl"] = returnUrl;
        }

        var request = new HttpRequestMessage(HttpMethod.Post, "/auth/logout") { Content = new FormUrlEncodedContent(form) };
        headers?.Invoke(request);
        return await app.SendAsync(request);
    }

    [Fact]
    public async Task Logout_with_antiforgery_token_ends_the_session()
    {
        await using var app = await TestApp.StartAsync();
        await app.LoginAsync();
        var (field, token) = await app.AntiforgeryAsync();
        var response = await PostLogoutAsync(app, token, field, "/goodbye", r => r.Headers.Add("Origin", "https://app.test"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/goodbye", response.Headers.Location!.OriginalString);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.False(app.Cookies.ContainsKey("__Host-ssojet"));
        Assert.Equal(HttpStatusCode.Redirect, (await app.GetAsync("/private")).StatusCode);
    }

    [Fact]
    public async Task Logout_without_antiforgery_token_is_refused()
    {
        await using var app = await TestApp.StartAsync();
        await app.LoginAsync();
        var response = await PostLogoutAsync(app, null, null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await app.GetAsync("/private")).StatusCode);
    }

    [Fact]
    public async Task Logout_with_a_forged_token_is_refused()
    {
        await using var app = await TestApp.StartAsync();
        await app.LoginAsync();
        var (field, _) = await app.AntiforgeryAsync();
        var response = await PostLogoutAsync(app, "forged", field);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("Sec-Fetch-Site", "cross-site")]
    [InlineData("Origin", "https://evil.test")]
    [InlineData("Origin", "null")]
    [InlineData("Origin", "http://app.test")]
    [InlineData("Origin", "not a url")]
    public async Task Cross_site_logout_is_refused(string header, string value)
    {
        await using var app = await TestApp.StartAsync();
        await app.LoginAsync();
        var (field, token) = await app.AntiforgeryAsync();
        var response = await PostLogoutAsync(app, token, field, null, r => r.Headers.TryAddWithoutValidation(header, value));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await app.GetAsync("/private")).StatusCode);
    }

    [Fact]
    public async Task Logout_by_get_is_not_allowed()
    {
        await using var app = await TestApp.StartAsync();
        var response = await app.GetAsync("/auth/logout");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Theory]
    [InlineData("https://evil.test/")]
    [InlineData("//evil.test")]
    public async Task Logout_ignores_unsafe_return_urls(string returnUrl)
    {
        await using var app = await TestApp.StartAsync();
        await app.LoginAsync();
        var (field, token) = await app.AntiforgeryAsync();
        var response = await PostLogoutAsync(app, token, field, returnUrl, r => r.Headers.Add("Sec-Fetch-Site", "same-origin"));
        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Logout_redirects_to_a_configured_end_session_endpoint()
    {
        await using var app = await TestApp.StartAsync(o => o.EndSessionEndpoint = new Uri("https://idp.test/logout"));
        await app.LoginAsync();
        var (field, token) = await app.AntiforgeryAsync();
        var response = await PostLogoutAsync(app, token, field, "/bye");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.Equal("https://idp.test/logout", location.GetLeftPart(UriPartial.Path));
        Assert.Contains("post_logout_redirect_uri=", location.Query, StringComparison.Ordinal);
        Assert.False(app.Cookies.ContainsKey("__Host-ssojet"));
    }
}
