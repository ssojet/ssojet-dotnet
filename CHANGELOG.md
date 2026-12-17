# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- `SSOJet` 0.1.0: `SSOJetManagementClient` for the Management API (users,
  tenants, members, invitations, roles, permissions, directories, admin
  portal, webhooks, events). `HttpClient`/`IHttpClientFactory` friendly
  (`services.AddSSOJetManagement`), System.Text.Json source generation
  (trimming and AOT compatible), async with `CancellationToken` everywhere,
  `IAsyncEnumerable<T>` pagination, cached client-credentials token with
  single-flight renewal, opt-in retries with backoff, jitter and
  `Retry-After`, typed exceptions.
- `SSOJet` 0.1.0: `WebhookVerifier`, Standard Webhooks signature verification
  with a constant-time comparison and a replay window.
- `SSOJet.AspNetCore` 0.1.0: `AddSSOJet()` configures the built-in OpenID
  Connect handler for SSOJet (code flow, PKCE S256, nonce, strict ID token
  validation, issuer-checked discovery) with a data-protected cookie session;
  `MapSSOJetEndpoints()` maps login and POST logout with antiforgery;
  callback at `/auth/callback`; a same-origin `returnTo` parameter (`ReturnTo`
  validation); login forwards `connection_id`, `connection`, `organization`,
  `login_hint` and `prompt`; `AddSSOJet(IConfiguration)` and
  `AddSSOJetManagement(IConfiguration)` read the standard `SSOJET_*`
  environment variables; `HttpRequest.VerifySSOJetWebhookAsync`.
