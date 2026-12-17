using System.Text.Json.Serialization;

namespace SSOJet.Management;

/// <summary>An admin portal session: a link that lets a tenant's IT administrator configure SSO and directories.</summary>
public sealed record PortalSession
{
    /// <summary>Opens the portal. It carries <see cref="Token"/>: give it only to the tenant's administrator.</summary>
    [JsonPropertyName("admin_sso_portal_url")]
    public string? Url { get; init; }

    /// <summary>The session token. Secret.</summary>
    [JsonPropertyName("admin_session_token")]
    public string? Token { get; init; }

    /// <summary>When the session expires.</summary>
    [JsonPropertyName("expiry_time")]
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>Redacts the URL and token.</summary>
    public override string ToString() => $"PortalSession {{ ExpiresAt = {ExpiresAt} }}";
}
