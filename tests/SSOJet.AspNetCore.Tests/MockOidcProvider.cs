using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace SSOJet.AspNetCore.Tests;

/// <summary>An in-process OpenID Connect provider with generated RSA keys.</summary>
public sealed class MockOidcProvider : IAsyncDisposable
{
    public const string Issuer = "https://idp.test/";
    public const string ClientId = "client-1";
    public const string ClientSecret = "secret-1";

    private readonly WebApplication _app;
    private readonly ConcurrentDictionary<string, Pending> _codes = new();

    public sealed record Pending(string Nonce, string Challenge, string Method, string RedirectUri);

    private MockOidcProvider(WebApplication app) => _app = app;

    public RsaSecurityKey SigningKey { get; private set; } = NewKey("k1");

    /// <summary>Keys published in the JWKS.</summary>
    public List<RsaSecurityKey> PublishedKeys { get; } = [];

    public string DiscoveryIssuer { get; set; } = Issuer;

    public ConcurrentBag<string> DiscoveryPaths { get; } = [];

    public int JwksRequests;
    public int DiscoveryRequests;

    public string? LastCodeVerifier { get; private set; }

    public string? LastTokenRequestClientSecret { get; private set; }

    /// <summary>Builds the ID token for a redeemed code. Default: a valid token.</summary>
    public Func<MockOidcProvider, string, string> IdTokenFactory { get; set; } = (p, nonce) => p.Sign(p.ValidClaims(nonce));

    public HttpMessageHandler Handler => _app.GetTestServer().CreateHandler();

    public static async Task<MockOidcProvider> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        var app = builder.Build();
        var provider = new MockOidcProvider(app);
        provider.PublishedKeys.Add(provider.SigningKey);

        app.MapGet("{**path}", (HttpContext ctx) =>
        {
            if (!ctx.Request.Path.Value!.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal))
            {
                return Results.NotFound();
            }

            Interlocked.Increment(ref provider.DiscoveryRequests);
            provider.DiscoveryPaths.Add(ctx.Request.Path.Value!);
            return Results.Json(new Dictionary<string, object>
            {
                ["issuer"] = provider.DiscoveryIssuer,
                ["authorization_endpoint"] = "https://idp.test/authorize",
                ["token_endpoint"] = "https://idp.test/oauth2/token",
                ["userinfo_endpoint"] = "https://idp.test/userinfo",
                ["jwks_uri"] = "https://idp.test/.well-known/jwks.json",
                ["response_types_supported"] = new[] { "code" },
                ["response_modes_supported"] = new[] { "query", "form_post" },
                ["code_challenge_methods_supported"] = new[] { "S256" },
                ["id_token_signing_alg_values_supported"] = new[] { "RS256" },
                ["token_endpoint_auth_methods_supported"] = new[] { "client_secret_basic", "client_secret_post" },
            });
        });
        app.MapGet("/.well-known/jwks.json", () =>
        {
            Interlocked.Increment(ref provider.JwksRequests);
            var keys = provider.PublishedKeys.Select(k =>
            {
                var p = k.Rsa.ExportParameters(false);
                return new Dictionary<string, string>
                {
                    ["kty"] = "RSA",
                    ["use"] = "sig",
                    ["alg"] = "RS256",
                    ["kid"] = k.KeyId,
                    ["n"] = Base64UrlEncoder.Encode(p.Modulus),
                    ["e"] = Base64UrlEncoder.Encode(p.Exponent),
                };
            });
            return Results.Json(new { keys });
        });
        app.MapPost("/oauth2/token", async (HttpContext ctx) =>
        {
            var form = await ctx.Request.ReadFormAsync();
            provider.LastCodeVerifier = form["code_verifier"];
            provider.LastTokenRequestClientSecret = form["client_secret"];
            if (form["grant_type"] != "authorization_code" || form["client_id"] != ClientId || form["client_secret"] != ClientSecret)
            {
                return Results.Json(new { error = "invalid_client" }, statusCode: 401);
            }

            if (!provider._codes.TryRemove(form["code"].ToString(), out var pending) || pending.RedirectUri != form["redirect_uri"])
            {
                return Results.Json(new { error = "invalid_grant" }, statusCode: 400);
            }

            var verifier = form["code_verifier"].ToString();
            var computed = Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
            if (pending.Method != "S256" || computed != pending.Challenge)
            {
                return Results.Json(new { error = "invalid_grant", error_description = "PKCE" }, statusCode: 400);
            }

            return Results.Json(new
            {
                access_token = "at-" + Guid.NewGuid().ToString("N"),
                token_type = "Bearer",
                expires_in = 3600,
                id_token = provider.IdTokenFactory(provider, pending.Nonce),
            });
        });

        await app.StartAsync();
        return provider;
    }

    /// <summary>Plays the authorization endpoint: records the request and returns a code.</summary>
    public string Authorize(IReadOnlyDictionary<string, string> query)
    {
        var code = "code-" + Guid.NewGuid().ToString("N");
        _codes[code] = new Pending(query["nonce"], query["code_challenge"], query["code_challenge_method"], query["redirect_uri"]);
        return code;
    }

    public void Rotate(string kid, bool publish)
    {
        SigningKey = NewKey(kid);
        if (publish)
        {
            PublishedKeys.Add(SigningKey);
        }
    }

    public Dictionary<string, object> ValidClaims(string nonce)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return new Dictionary<string, object>
        {
            ["iss"] = Issuer,
            ["aud"] = ClientId,
            ["sub"] = "user-123",
            ["name"] = "Jane Doe",
            ["email"] = "jane@example.com",
            ["nonce"] = nonce,
            ["iat"] = now,
            ["nbf"] = now,
            ["exp"] = now + 300,
        };
    }

    public string Sign(Dictionary<string, object> claims, SecurityKey? key = null, string alg = SecurityAlgorithms.RsaSha256)
    {
        var handler = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false };
        return handler.CreateToken(JsonSerializer.Serialize(claims), new SigningCredentials(key ?? SigningKey, alg));
    }

    public static string UnsignedToken(Dictionary<string, object> claims)
    {
        var header = Base64UrlEncoder.Encode("""{"alg":"none","typ":"JWT"}""");
        var payload = Base64UrlEncoder.Encode(JsonSerializer.Serialize(claims));
        return header + "." + payload + ".";
    }

    private static RsaSecurityKey NewKey(string kid) => new(RSA.Create(2048)) { KeyId = kid };

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();
}
