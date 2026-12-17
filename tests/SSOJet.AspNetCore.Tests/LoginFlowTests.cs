using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace SSOJet.AspNetCore.Tests;

public class LoginFlowTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_redirects_with_code_flow_pkce_s256_state_and_nonce()
    {
        await using var app = await TestApp.StartAsync();
        var q = await app.StartLoginAsync();
        Assert.Equal(MockOidcProvider.ClientId, q["client_id"]);
        Assert.Equal("code", q["response_type"]);
        // Query is the default response mode of the code flow, so it is not sent.
        Assert.Equal("query", q.GetValueOrDefault("response_mode", "query"));
        Assert.Equal("https://app.test/signin-ssojet", q["redirect_uri"]);
        Assert.Equal("S256", q["code_challenge_method"]);
        Assert.Equal(43, q["code_challenge"].Length);
        Assert.Equal(["openid", "profile", "email"], q["scope"].Split(' '));
        Assert.True(q["nonce"].Length >= 32);
        Assert.True(q["state"].Length >= 32);
        Assert.DoesNotContain(MockOidcProvider.ClientSecret, string.Join("&", q.Values));
        Assert.DoesNotContain("x-client-SKU", q.Keys);

        var second = await app.StartLoginAsync();
        Assert.NotEqual(q["nonce"], second["nonce"]);
        Assert.NotEqual(q["state"], second["state"]);
        Assert.NotEqual(q["code_challenge"], second["code_challenge"]);
    }

    [Fact]
    public async Task Correlation_and_nonce_cookies_are_secure_httponly_lax()
    {
        await using var app = await TestApp.StartAsync();
        await app.StartLoginAsync();
        var cookies = app.SetCookieHeaders.Where(h => h.StartsWith(".AspNetCore.", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, cookies.Count);
        Assert.All(cookies, h =>
        {
            Assert.Contains("secure", h, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("httponly", h, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("samesite=lax", h, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public async Task Full_login_creates_a_protected_session_cookie()
    {
        await using var app = await TestApp.StartAsync();
        var callback = await app.LoginAsync("/private?tab=1");
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal("/private?tab=1", callback.Headers.Location!.OriginalString);

        // The PKCE verifier sent at the token endpoint matched the challenge.
        Assert.Matches("^[A-Za-z0-9_-]{43,128}$", app.Idp.LastCodeVerifier!);

        var session = app.SetCookieHeaders.Single(h => h.StartsWith("__Host-ssojet=", StringComparison.Ordinal));
        Assert.Contains("path=/", session, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", session, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", session, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", session, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", session, StringComparison.OrdinalIgnoreCase);
        // The ticket is encrypted: no claim appears in clear.
        Assert.DoesNotContain("jane", Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(app.Cookies["__Host-ssojet"])), StringComparison.OrdinalIgnoreCase);

        var page = await app.GetAsync("/private");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal("Jane Doe|user-123|jane@example.com", await page.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Tokens_are_not_stored_unless_asked()
    {
        await using var app = await TestApp.StartAsync();
        await app.LoginAsync();
        var small = app.Cookies["__Host-ssojet"].Length;

        await using var withTokens = await TestApp.StartAsync(o => o.SaveTokens = true);
        await withTokens.LoginAsync();
        var large = withTokens.Cookies.Where(c => c.Key.StartsWith("__Host-ssojet", StringComparison.Ordinal)).Sum(c => c.Value.Length);
        Assert.True(large > small + 500, $"{small} vs {large}");
    }

    [Fact]
    public async Task Tampered_session_cookie_is_rejected()
    {
        await using var app = await TestApp.StartAsync();
        await app.LoginAsync();
        var value = app.Cookies["__Host-ssojet"];
        var bytes = Base64UrlEncoder.DecodeBytes(value);
        bytes[bytes.Length / 2] ^= 0x01;
        app.Cookies["__Host-ssojet"] = Base64UrlEncoder.Encode(bytes);

        var page = await app.GetAsync("/private");
        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        Assert.StartsWith("https://idp.test/authorize", page.Headers.Location!.AbsoluteUri);
    }

    [Fact]
    public async Task Unauthenticated_requests_are_challenged()
    {
        await using var app = await TestApp.StartAsync();
        var page = await app.GetAsync("/private");
        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        Assert.StartsWith("https://idp.test/authorize", page.Headers.Location!.AbsoluteUri);
    }

    [Fact]
    public async Task A_new_login_replaces_the_session()
    {
        await using var app = await TestApp.StartAsync();
        await app.LoginAsync();
        var first = app.Cookies["__Host-ssojet"];
        await app.LoginAsync();
        Assert.NotEqual(first, app.Cookies["__Host-ssojet"]);
    }

    [Fact]
    public async Task State_mismatch_is_rejected_without_calling_the_token_endpoint()
    {
        await using var app = await TestApp.StartAsync();
        var q = await app.StartLoginAsync();
        var code = app.Idp.Authorize(q);
        var response = await app.CallbackAsync(code, q["state"] + "x");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(app.Idp.LastCodeVerifier);
        Assert.False(app.Cookies.ContainsKey("__Host-ssojet"));
    }

    [Fact]
    public async Task State_is_single_use()
    {
        await using var app = await TestApp.StartAsync();
        var q = await app.StartLoginAsync();
        var ok = await app.CallbackAsync(app.Idp.Authorize(q), q["state"]);
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        Assert.DoesNotContain(app.Cookies.Keys, k => k.StartsWith(".AspNetCore.Correlation", StringComparison.Ordinal));
        Assert.DoesNotContain(app.Cookies.Keys, k => k.StartsWith(".AspNetCore.OpenIdConnect.Nonce", StringComparison.Ordinal));

        // The correlation and nonce cookies were consumed: replaying the callback fails.
        app.Cookies.Remove("__Host-ssojet");
        var replay = await app.CallbackAsync(app.Idp.Authorize(q), q["state"]);
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        Assert.False(app.Cookies.ContainsKey("__Host-ssojet"));
    }

    [Fact]
    public async Task Callback_without_correlation_cookie_is_rejected()
    {
        await using var app = await TestApp.StartAsync();
        var q = await app.StartLoginAsync();
        app.Cookies.Clear();
        var response = await app.CallbackAsync(app.Idp.Authorize(q), q["state"]);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(app.Cookies.ContainsKey("__Host-ssojet"));
    }

    [Fact]
    public async Task Provider_error_is_handled_without_leaking_details()
    {
        await using var app = await TestApp.StartAsync();
        var q = await app.StartLoginAsync();
        var response = await app.GetAsync($"/signin-ssojet?error=access_denied&error_description=secret%20details&state={Uri.EscapeDataString(q["state"])}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain("secret details", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Failures_redirect_to_the_error_path_when_set()
    {
        await using var app = await TestApp.StartAsync(o => o.ErrorPath = "/login-failed");
        var q = await app.StartLoginAsync();
        var response = await app.CallbackAsync("bad-code", q["state"]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/login-failed", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Wrong_pkce_verifier_is_refused_by_the_provider()
    {
        await using var app = await TestApp.StartAsync();
        var q = await app.StartLoginAsync();
        q["code_challenge"] = Base64UrlEncoder.Encode(SHA256.HashData("other"u8.ToArray()));
        var response = await app.CallbackAsync(app.Idp.Authorize(q), q["state"]);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(app.Cookies.ContainsKey("__Host-ssojet"));
    }

    [Fact]
    public async Task Discovery_with_another_issuer_is_refused()
    {
        var idp = await MockOidcProvider.StartAsync();
        idp.DiscoveryIssuer = "https://evil.test/";
        await using var app = await TestApp.StartAsync(idp: idp);
        await Assert.ThrowsAnyAsync<Exception>(() => app.GetAsync("/auth/login?returnUrl=/"));
    }

    [Fact]
    public async Task Custom_issuer_reads_discovery_from_the_issuer()
    {
        var idp = await MockOidcProvider.StartAsync();
        idp.DiscoveryIssuer = "https://idp.test/v1/";
        idp.IdTokenFactory = (p, nonce) =>
        {
            var claims = p.ValidClaims(nonce);
            claims["iss"] = "https://idp.test/v1/";
            return p.Sign(claims);
        };
        await using var app = await TestApp.StartAsync(o => o.Issuer = new Uri("https://idp.test/v1/"), idp);
        var response = await app.LoginAsync();
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/private", response.Headers.Location!.OriginalString);
        Assert.Equal(["/v1/.well-known/openid-configuration"], idp.DiscoveryPaths.Distinct());
    }
}
