using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace SSOJet.AspNetCore.Tests;

public class IdTokenValidationTests
{
    private static async Task AssertRejectedAsync(Func<MockOidcProvider, string, string> factory)
    {
        await using var app = await TestApp.StartAsync();
        app.Idp.IdTokenFactory = factory;
        var response = await app.LoginAsync();
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(app.Cookies.ContainsKey("__Host-ssojet"), "no session after a rejected ID token");
    }

    private static Func<MockOidcProvider, string, string> With(Action<Dictionary<string, object>> change) => (p, nonce) =>
    {
        var claims = p.ValidClaims(nonce);
        change(claims);
        return p.Sign(claims);
    };

    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    [Fact]
    public Task Bad_signature_is_rejected() => AssertRejectedAsync((p, nonce) =>
    {
        var token = p.Sign(p.ValidClaims(nonce));
        var parts = token.Split('.');
        var sig = Base64UrlEncoder.DecodeBytes(parts[2]);
        sig[0] ^= 0xFF;
        return $"{parts[0]}.{parts[1]}.{Base64UrlEncoder.Encode(sig)}";
    });

    [Fact]
    public Task Tampered_payload_is_rejected() => AssertRejectedAsync((p, nonce) =>
    {
        var token = p.Sign(p.ValidClaims(nonce));
        var parts = token.Split('.');
        var payload = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(parts[1])).Replace("user-123", "admin-1", StringComparison.Ordinal);
        return $"{parts[0]}.{Base64UrlEncoder.Encode(payload)}.{parts[2]}";
    });

    [Fact]
    public Task Key_not_in_jwks_is_rejected() => AssertRejectedAsync((p, nonce) =>
        p.Sign(p.ValidClaims(nonce), new RsaSecurityKey(RSA.Create(2048)) { KeyId = "k1" }));

    [Fact]
    public Task Wrong_issuer_is_rejected() => AssertRejectedAsync(With(c => c["iss"] = "https://evil.test/"));

    [Fact]
    public Task Issuer_without_trailing_slash_is_rejected() => AssertRejectedAsync(With(c => c["iss"] = "https://idp.test"));

    [Fact]
    public Task Wrong_audience_is_rejected() => AssertRejectedAsync(With(c => c["aud"] = "other-client"));

    [Fact]
    public Task Expired_token_is_rejected() => AssertRejectedAsync(With(c =>
    {
        c["iat"] = Now - 3600;
        c["nbf"] = Now - 3600;
        c["exp"] = Now - 120; // beyond the 60 s leeway
    }));

    [Fact]
    public Task Not_yet_valid_token_is_rejected() => AssertRejectedAsync(With(c => c["nbf"] = Now + 600));

    [Fact]
    public Task Missing_exp_is_rejected() => AssertRejectedAsync(With(c => c.Remove("exp")));

    [Fact]
    public Task Missing_iat_is_rejected() => AssertRejectedAsync(With(c => c.Remove("iat")));

    [Fact]
    public Task Missing_sub_is_rejected() => AssertRejectedAsync(With(c => c.Remove("sub")));

    [Fact]
    public Task Nonce_mismatch_is_rejected() => AssertRejectedAsync(With(c => c["nonce"] = "another-nonce"));

    [Fact]
    public Task Missing_nonce_is_rejected() => AssertRejectedAsync(With(c => c.Remove("nonce")));

    [Fact]
    public Task Alg_none_is_rejected() => AssertRejectedAsync((p, nonce) => MockOidcProvider.UnsignedToken(p.ValidClaims(nonce)));

    [Fact]
    public Task Hs256_signed_with_the_client_secret_is_rejected() => AssertRejectedAsync((p, nonce) =>
        p.Sign(p.ValidClaims(nonce), new SymmetricSecurityKey(Encoding.UTF8.GetBytes(MockOidcProvider.ClientSecret.PadRight(32, 'x'))) { KeyId = "k1" },
            SecurityAlgorithms.HmacSha256));

    [Fact]
    public Task Alg_none_with_a_bogus_signature_is_rejected() => AssertRejectedAsync((p, nonce) =>
        MockOidcProvider.UnsignedToken(p.ValidClaims(nonce)) + "c2ln");

    [Fact]
    public Task Rs512_is_rejected() => AssertRejectedAsync((p, nonce) =>
        p.Sign(p.ValidClaims(nonce), null, SecurityAlgorithms.RsaSha512));

    [Fact]
    public async Task Small_clock_skew_is_tolerated()
    {
        await using var app = await TestApp.StartAsync();
        app.Idp.IdTokenFactory = With(c =>
        {
            c["iat"] = Now - 120;
            c["nbf"] = Now - 120;
            c["exp"] = Now - 20; // within the 60 s leeway
        });
        var response = await app.LoginAsync();
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/private", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Audience_array_containing_the_client_is_accepted()
    {
        await using var app = await TestApp.StartAsync();
        app.Idp.IdTokenFactory = With(c => c["aud"] = new[] { MockOidcProvider.ClientId, "other" });
        var response = await app.LoginAsync();
        Assert.Equal("/private", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Unknown_kid_triggers_one_rate_limited_jwks_refetch()
    {
        await using var app = await TestApp.StartAsync();
        Assert.Equal("/private", (await app.LoginAsync()).Headers.Location!.OriginalString);
        Assert.Equal(1, app.Idp.JwksRequests);

        // The provider rotates to a new key and publishes it.
        app.Idp.Rotate("k2", publish: true);
        // Microsoft.IdentityModel refreshes the keys in the background after an
        // unknown kid, so the new key is picked up within a few attempts rather
        // than on a fixed one. Retry briefly instead of racing that refresh.
        var signedIn = false;
        for (var i = 0; i < 20 && !signedIn; i++)
        {
            signedIn = (await app.LoginAsync()).Headers.Location?.OriginalString == "/private";
            if (!signedIn)
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
            }
        }
        Assert.True(signedIn, "the rotated key was never picked up");
        Assert.Equal(2, app.Idp.JwksRequests);

        // An unknown key again, right after: no further fetch (rate-limited), and the token is refused.
        app.Idp.Rotate("k3", publish: false);
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await app.LoginAsync()).StatusCode);
        }

        Assert.Equal(2, app.Idp.JwksRequests);
    }
}
