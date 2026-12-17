# SSOJet .NET SDK

Official .NET SDK for [SSOJet](https://ssojet.com): enterprise SSO (SAML and
OIDC), SCIM directories and user management for your application.

| Package | What it does |
|---|---|
| `SSOJet` | Management API client and webhook verification |
| `SSOJet.AspNetCore` | Sign-in for ASP.NET Core: the built-in OpenID Connect handler configured for SSOJet, a cookie session, login and logout endpoints |

Targets .NET 10 (LTS) and .NET 11.

```sh
dotnet add package SSOJet.AspNetCore   # sign-in (includes SSOJet)
dotnet add package SSOJet              # Management API and webhooks only
```

## Sign-in with ASP.NET Core

```csharp
var builder = WebApplication.CreateBuilder(args);

// Reads SSOJET_DOMAIN, SSOJET_CLIENT_ID, SSOJET_CLIENT_SECRET and, when set,
// SSOJET_REDIRECT_URI, SSOJET_POST_LOGOUT_REDIRECT_URI and SSOJET_ISSUER.
builder.Services.AddSSOJet(builder.Configuration);
builder.Services.AddAuthorization();

// Required when running more than one instance: share and protect the key ring.
// builder.Services.AddDataProtection().PersistKeysTo...().ProtectKeysWith...();

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();

app.MapSSOJetEndpoints();   // GET /auth/login?returnTo=/path, POST /auth/logout

app.MapGet("/", (ClaimsPrincipal user) => $"Hello {user.Identity!.Name}").RequireAuthorization();
app.Run();
```

Register `https://<your-app>/auth/callback` as a redirect URI of the
application in the SSOJet dashboard (or set `SSOJET_REDIRECT_URI` to the exact
URL when the app runs behind a proxy).

`/auth/login` forwards `connection_id`, `connection`, `organization`,
`login_hint` and `prompt` to SSOJet's authorization request, for example
`/auth/login?organization=org_123&returnTo=/dashboard`; any other query
parameter is ignored. `returnTo` must be a same-origin path; anything else
becomes `/`.

To set options in code instead, use the other overload:
`builder.Services.AddSSOJet(options => { options.Domain = ...; })`, or pass
both: `AddSSOJet(builder.Configuration, options => ...)`.

| Environment variable | Option |
|---|---|
| `SSOJET_DOMAIN` | `Domain` |
| `SSOJET_CLIENT_ID` | `ClientId` |
| `SSOJET_CLIENT_SECRET` | `ClientSecret` |
| `SSOJET_REDIRECT_URI` | `RedirectUri` |
| `SSOJET_POST_LOGOUT_REDIRECT_URI` | `PostLogoutRedirectUri` |
| `SSOJET_ISSUER` | `Issuer` |
| `SSOJET_MANAGEMENT_CLIENT_ID`, `SSOJET_MANAGEMENT_CLIENT_SECRET` | `AddSSOJetManagement(builder.Configuration)` |
| `SSOJET_WEBHOOK_SECRET` | `new WebhookVerifier(...)`, see below |

The session is an ASP.NET Core cookie protected by Data Protection, so
`SSOJET_SESSION_ENCRYPTION_KEY` is not used; configure the Data Protection
key ring instead.

Logout is a POST with an antiforgery token:

```html
<form method="post" action="/auth/logout">
  @Html.AntiForgeryToken()  <!-- or <AntiforgeryToken /> in Blazor -->
  <input type="hidden" name="returnTo" value="/" />
  <button>Sign out</button>
</form>
```

`AddSSOJet` sets the cookie scheme (`SSOJet.Cookie`) as default and the
OpenID Connect scheme (`SSOJet`) as the challenge scheme, so any
`[Authorize]` endpoint starts sign-in. Options:

| Option | Default | |
|---|---|---|
| `Domain`, `ClientId`, `ClientSecret` | required | |
| `Issuer` | `https://{Domain}/` | set `https://{Domain}/v1/` for projects on the `/v1/` endpoints |
| `CallbackPath` | `/auth/callback` | the path of `RedirectUri` when that is set |
| `RedirectUri` | built from the request | full callback URL, for apps behind a proxy |
| `PostLogoutRedirectUri` | `/` | where logout lands when no safe `returnTo` is given |
| `Scopes` | `openid profile email` | add `offline_access` for a refresh token |
| `SaveTokens` | `false` | store tokens in the cookie for `HttpContext.GetTokenAsync` |
| `GetClaimsFromUserInfoEndpoint` | `false` | |
| `ClockSkew` | 1 minute | at most 5 minutes |
| `SessionLifetime` | 8 hours, sliding | |
| `EndSessionEndpoint` | none | SSOJet advertises none: logout is local unless set |
| `ErrorPath` | none (HTTP 400) | local path to show when sign-in fails |

Use the handler's own options for anything else, for example
`builder.Services.Configure<OpenIdConnectOptions>(SSOJetDefaults.AuthenticationScheme, o => ...)`.

## Management API

```csharp
// Reads SSOJET_MANAGEMENT_CLIENT_ID and SSOJET_MANAGEMENT_CLIENT_SECRET.
builder.Services.AddSSOJetManagement(builder.Configuration, options =>
{
    options.Retry.MaxRetries = 3; // retries are off by default
});

// Inject SSOJetManagementClient (a thread-safe singleton).
var tenant = await client.Tenants.CreateAsync(new CreateTenantRequest
{
    Name = "acme",
    Domains = ["acme.com"],
}, cancellationToken);

await foreach (var user in client.Users.ListAllAsync(new ListUsersOptions { Limit = 100 }, cancellationToken))
{
    Console.WriteLine(user.Email);
}

var portal = await client.AdminPortal.GenerateLinkAsync(tenant.Id, cancellationToken);
```

Without dependency injection: `new SSOJetManagementClient(httpClient, options)`
with a long-lived `HttpClient`.

Resources: `Users`, `Tenants`, `Members`, `Invitations`, `Roles`,
`Permissions`, `Directories`, `AdminPortal`, `Webhooks`, `Events`. Every
method is async and takes a `CancellationToken`; every list has `ListAsync`
(one page, `Page<T>.NextCursor`) and `ListAllAsync` (`IAsyncEnumerable<T>`).

Errors are typed: `SSOJetNotFoundException` (404), `SSOJetRateLimitException`
(429, or SSOJet's 401 with error code 1030; `RetryAfter`),
`SSOJetAuthenticationException` (401/403), `SSOJetConflictException` (409;
`Error == "last_owner"` when removing a tenant's last owner),
`SSOJetValidationException` (400/422), `SSOJetApiException` (others), all
with `StatusCode`, `Error`, `ErrorCode`, `ErrorDescription` and `RequestId`;
`SSOJetNetworkException` for connection failures and timeouts.

The client's credentials can act on every tenant: call it from server code
only, after checking that the signed-in user may perform the action.

## Webhooks

```csharp
var verifier = new WebhookVerifier(builder.Configuration["SSOJET_WEBHOOK_SECRET"]!);

app.MapPost("/webhooks/ssojet", async (HttpRequest request) =>
{
    try
    {
        var evt = await request.VerifySSOJetWebhookAsync(verifier);
        // evt.Id is stable across retries: use it to ignore duplicates.
        // evt.Type, e.g. "user.created"; evt.Data is a JsonElement.
        return Results.Ok();
    }
    catch (WebhookVerificationException)
    {
        return Results.BadRequest();
    }
});
```

Outside ASP.NET Core, call `verifier.Verify(rawBody, webhookId,
webhookTimestamp, webhookSignature)` with the raw body bytes.

## Security notes

- Authorization code flow with PKCE S256, state and nonce on every login;
  ID tokens must be RS256-signed by a key of the discovery JWKS, with the exact
  issuer, your client ID in `aud`, and `exp`, `iat` and the nonce present.
- The session cookie is `__Host-ssojet`: HttpOnly, Secure, SameSite=Lax,
  encrypted and authenticated by ASP.NET Core Data Protection. Serve the app
  over https.
- Logout is POST-only with antiforgery and cross-site checks; return URLs
  must be same-origin relative paths.
- Secrets never appear in exceptions or `ToString()` output.

See [SECURITY.md](SECURITY.md) to report a vulnerability.

## Development

Everything runs in the official SDK container; nothing needs installing:

```sh
docker run --rm -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:11.0 \
  sh -c 'dotnet format SSOJet.slnx --verify-no-changes && dotnet test --solution SSOJet.slnx -c Release'
```

## License

MIT, see [LICENSE](LICENSE).
