namespace SSOJet.AspNetCore;

/// <summary>Configures SSOJet sign-in.</summary>
public sealed class SSOJetOptions
{
    /// <summary>Your SSOJet domain, for example <c>auth.example.com</c>, without scheme or path. Required.</summary>
    public string Domain { get; set; } = string.Empty;

    /// <summary>
    /// The token issuer. Default <c>https://{Domain}/</c>. Set it only for a project on the
    /// <c>/v1/</c> endpoints (<c>https://{Domain}/v1/</c>), whose discovery document is then read from
    /// <c>{Issuer}.well-known/openid-configuration</c>.
    /// </summary>
    public Uri? Issuer { get; set; }

    /// <summary>The application's client ID. Required.</summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>The application's client secret. Required. Never logged.</summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>The callback path registered as redirect URI in SSOJet. Default <c>/signin-ssojet</c>.</summary>
    public string CallbackPath { get; set; } = SSOJetDefaults.CallbackPath;

    /// <summary>The scopes requested. <c>openid</c> is always included. Default <c>openid profile email</c>.</summary>
    public ICollection<string> Scopes { get; } = ["openid", "profile", "email"];

    /// <summary>
    /// Stores the access, refresh and ID tokens in the session cookie, for
    /// <c>HttpContext.GetTokenAsync</c>. Default false: the cookie stays small and holds no tokens.
    /// </summary>
    public bool SaveTokens { get; set; }

    /// <summary>Adds the claims of the userinfo endpoint to the session. Default false.</summary>
    public bool GetClaimsFromUserInfoEndpoint { get; set; }

    /// <summary>Allowed clock difference when validating tokens. Default 1 minute; at most 5 minutes.</summary>
    public TimeSpan ClockSkew { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>How long a session lasts without activity (sliding). Default 8 hours.</summary>
    public TimeSpan SessionLifetime { get; set; } = TimeSpan.FromHours(8);

    /// <summary>The session cookie name. Default <see cref="SSOJetDefaults.CookieName"/>.</summary>
    public string CookieName { get; set; } = SSOJetDefaults.CookieName;

    /// <summary>
    /// An end-session endpoint for single logout. SSOJet's discovery document advertises none, so
    /// by default logout ends the local session only.
    /// </summary>
    public Uri? EndSessionEndpoint { get; set; }

    /// <summary>
    /// Where to send the browser when sign-in fails at SSOJet or in validation, as a local path.
    /// Default: answer HTTP 400.
    /// </summary>
    public string? ErrorPath { get; set; }

    /// <summary>Redacts the client secret.</summary>
    public override string ToString() =>
        $"SSOJetOptions {{ Domain = {Domain}, ClientId = {ClientId}, ClientSecret = {(string.IsNullOrEmpty(ClientSecret) ? "" : "[REDACTED]")} }}";

    internal Uri ExpectedIssuer => Issuer ?? new Uri("https://" + Domain + "/");

    internal Uri MetadataAddress => Issuer is null
        ? new Uri("https://" + Domain + "/.well-known/openid-configuration")
        : new Uri(Issuer.AbsoluteUri.TrimEnd('/') + "/.well-known/openid-configuration");

    private static bool IsHost(string? domain) =>
        !string.IsNullOrWhiteSpace(domain) &&
        domain.IndexOfAny(['/', '\\', '?', '#', '@', ' ']) < 0 &&
        Uri.TryCreate("https://" + domain, UriKind.Absolute, out var u) &&
        string.Equals(u.Authority, domain, StringComparison.OrdinalIgnoreCase);

    internal void Validate()
    {
        if (!IsHost(Domain))
        {
            throw new ArgumentException("SSOJet: Domain is required, as a host name without scheme or path (for example auth.example.com).", nameof(Domain));
        }

        if (string.IsNullOrWhiteSpace(ClientId))
        {
            throw new ArgumentException("SSOJet: ClientId is required.", nameof(ClientId));
        }

        if (string.IsNullOrEmpty(ClientSecret))
        {
            throw new ArgumentException("SSOJet: ClientSecret is required.", nameof(ClientSecret));
        }

        if (Issuer is not null && (!Issuer.IsAbsoluteUri || Issuer.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("SSOJet: Issuer must be an absolute https URL.", nameof(Issuer));
        }

        if (EndSessionEndpoint is not null && (!EndSessionEndpoint.IsAbsoluteUri || EndSessionEndpoint.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("SSOJet: EndSessionEndpoint must be an absolute https URL.", nameof(EndSessionEndpoint));
        }

        if (string.IsNullOrEmpty(CallbackPath) || CallbackPath[0] != '/')
        {
            throw new ArgumentException("SSOJet: CallbackPath must start with '/'.", nameof(CallbackPath));
        }

        if (ClockSkew < TimeSpan.Zero || ClockSkew > TimeSpan.FromMinutes(5))
        {
            throw new ArgumentOutOfRangeException(nameof(ClockSkew), "SSOJet: ClockSkew must be between 0 and 5 minutes.");
        }

        if (SessionLifetime <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(SessionLifetime), "SSOJet: SessionLifetime must be positive.");
        }

        if (ErrorPath is not null && !ReturnUrl.IsSafe(ErrorPath))
        {
            throw new ArgumentException("SSOJet: ErrorPath must be a local path.", nameof(ErrorPath));
        }
    }
}
