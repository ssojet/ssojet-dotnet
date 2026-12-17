namespace SSOJet.AspNetCore;

/// <summary>Default names used by the SSOJet ASP.NET Core integration.</summary>
public static class SSOJetDefaults
{
    /// <summary>The OpenID Connect authentication scheme.</summary>
    public const string AuthenticationScheme = "SSOJet";

    /// <summary>The cookie authentication scheme holding the session.</summary>
    public const string CookieScheme = "SSOJet.Cookie";

    /// <summary>The display name of the scheme.</summary>
    public const string DisplayName = "SSOJet";

    /// <summary>The session cookie name. The <c>__Host-</c> prefix pins it to this host, path <c>/</c> and https.</summary>
    public const string CookieName = "__Host-ssojet";

    /// <summary>The OpenID Connect callback path.</summary>
    public const string CallbackPath = "/auth/callback";

    /// <summary>Query parameters of the login endpoint forwarded to the authorization request. Nothing else is.</summary>
    internal static readonly string[] ForwardedLoginParameters = ["connection_id", "connection", "organization", "login_hint", "prompt"];
}
