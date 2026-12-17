# Security Policy

## Reporting a vulnerability

Please do not open a public issue for a security problem. Report it
privately through GitHub's private vulnerability reporting: the **Security**
tab of this repository, then **Report a vulnerability**.

Include the affected package and version, a description of the issue and, if
possible, steps to reproduce. We acknowledge reports within three business
days and keep you informed until a fix is released. We credit reporters who
wish to be credited.

## Supported versions

Before 1.0, only the latest release receives security fixes.

| Version | Supported |
|---------|-----------|
| 0.1.x   | Yes       |

## How this SDK protects you

- **Sign-in** (`SSOJet.AspNetCore`): authorization code flow with PKCE S256;
  state and nonce from a CSPRNG, bound to HttpOnly, Secure, SameSite=Lax
  correlation and nonce cookies that are consumed by the callback. ID tokens
  are verified by the ASP.NET Core OpenID Connect handler: RS256 signature
  only (`none`, `HS*` and other algorithms refused), exact issuer, audience
  containing the client ID, `exp` and `iat` required, `nbf`, nonce, and a
  one-minute clock leeway (at most five). Discovery documents whose issuer is
  not the expected one are refused. An unknown key ID triggers one JWKS
  refetch, rate-limited to one per five minutes.
- **Sessions**: the cookie ticket is protected by ASP.NET Core Data
  Protection (authenticated encryption); the cookie is `__Host-` prefixed,
  HttpOnly, Secure and SameSite=Lax. Each login issues a new ticket. Tokens
  are not stored in the cookie unless `SaveTokens` is set.
- **Logout**: POST only, with an antiforgery token, and refused when the
  browser marks the request cross-site (`Sec-Fetch-Site`, `Origin`).
- **Redirects**: `returnUrl` must be a same-origin relative path; `//host`,
  `/\host`, absolute URLs, control characters and percent-encoded variants
  are refused.
- **Management API** (`SSOJet`): https only (http for loopback); every path
  segment escaped and `.`/`..` refused; the client secret and access tokens
  never appear in exceptions or `ToString()`; retries are off by default and,
  when on, server errors are retried only for idempotent methods.
- **Webhooks**: HMAC-SHA256 over `id.timestamp.body`, compared with
  `CryptographicOperations.FixedTimeEquals`, strict base64, five-minute replay
  window in both directions by default.

## Your part

- Persist and share the Data Protection key ring when running more than one
  instance (`AddDataProtection().PersistKeysTo...().ProtectKeysWith...()`),
  and keep it out of source control.
- Keep client secrets in a secret store, not in `appsettings.json`.
- Never send management credentials, access tokens, admin portal links or
  invitation links to a browser other than the intended one.
- A management client can act on every tenant: check that the signed-in user
  may perform an action before performing it for them.
