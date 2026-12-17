using System.Net;
using Microsoft.Extensions.Configuration;

namespace SSOJet.Management;

/// <summary>Configures <see cref="SSOJetManagementClient"/>.</summary>
public sealed class SSOJetManagementOptions
{
    /// <summary>The Management API of SSOJet's cloud.</summary>
    public static readonly Uri DefaultBaseUrl = new("https://api.ssojet.com/api/v1");

    /// <summary>The scope requested by default: full management access.</summary>
    public const string DefaultScope = "sys_owner";

    /// <summary>Client ID of a machine-to-machine application.</summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>Client secret of a machine-to-machine application. Never logged.</summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>
    /// Base URL of the Management API. Default <see cref="DefaultBaseUrl"/>. Must be https
    /// (http only for loopback addresses).
    /// </summary>
    public Uri BaseUrl { get; set; } = DefaultBaseUrl;

    /// <summary>Scope requested with the token. Default <see cref="DefaultScope"/>; <c>read</c> gives a read-only client.</summary>
    public string Scope { get; set; } = DefaultScope;

    /// <summary>Retry policy. Retries are off unless <see cref="RetryOptions.MaxRetries"/> is above zero.</summary>
    public RetryOptions Retry { get; set; } = new();

    /// <summary>Prepended to the SDK's own <c>User-Agent</c>.</summary>
    public string? UserAgent { get; set; }

    /// <summary>
    /// Reads <c>SSOJET_MANAGEMENT_CLIENT_ID</c> and <c>SSOJET_MANAGEMENT_CLIENT_SECRET</c> from
    /// <paramref name="configuration"/>. Unset values are left alone.
    /// </summary>
    public SSOJetManagementOptions ApplyStandardConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        if (configuration["SSOJET_MANAGEMENT_CLIENT_ID"] is { Length: > 0 } clientId)
        {
            ClientId = clientId;
        }

        if (configuration["SSOJET_MANAGEMENT_CLIENT_SECRET"] is { Length: > 0 } clientSecret)
        {
            ClientSecret = clientSecret;
        }

        return this;
    }

    /// <summary>Redacts the client secret.</summary>
    public override string ToString() =>
        $"SSOJetManagementOptions {{ ClientId = {ClientId}, ClientSecret = {(string.IsNullOrEmpty(ClientSecret) ? "" : "[REDACTED]")}, BaseUrl = {BaseUrl}, Scope = {Scope} }}";

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(ClientId))
        {
            throw new ArgumentException("SSOJet: ClientId is required.", nameof(ClientId));
        }

        if (string.IsNullOrEmpty(ClientSecret))
        {
            throw new ArgumentException("SSOJet: ClientSecret is required.", nameof(ClientSecret));
        }

        if (BaseUrl is null || !BaseUrl.IsAbsoluteUri || !string.IsNullOrEmpty(BaseUrl.Query) ||
            !string.IsNullOrEmpty(BaseUrl.Fragment) || !string.IsNullOrEmpty(BaseUrl.UserInfo))
        {
            throw new ArgumentException("SSOJet: BaseUrl must be an absolute URL without query, fragment or credentials.", nameof(BaseUrl));
        }

        var https = BaseUrl.Scheme == Uri.UriSchemeHttps;
        var loopbackHttp = BaseUrl.Scheme == Uri.UriSchemeHttp && IsLoopback(BaseUrl);
        if (!https && !loopbackHttp)
        {
            throw new ArgumentException("SSOJet: BaseUrl must use https.", nameof(BaseUrl));
        }

        if (string.IsNullOrWhiteSpace(Scope))
        {
            throw new ArgumentException("SSOJet: Scope must not be empty.", nameof(Scope));
        }

        ArgumentNullException.ThrowIfNull(Retry);
        Retry.Validate();
    }

    private static bool IsLoopback(Uri uri) =>
        uri.IsLoopback || (IPAddress.TryParse(uri.Host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip));
}

/// <summary>
/// Opt-in retry policy: exponential backoff with jitter, honouring <c>Retry-After</c>. Rate-limited
/// requests are always retryable (the server did not process them); server errors and network
/// failures are retried only for idempotent methods (GET, PUT, DELETE).
/// </summary>
public sealed class RetryOptions
{
    /// <summary>How many times a retryable request is retried. Default 0: retries are off.</summary>
    public int MaxRetries { get; set; }

    /// <summary>The first backoff delay. Default 500 ms.</summary>
    public TimeSpan MinDelay { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>The longest wait between attempts, also capping <c>Retry-After</c>. Default 30 s.</summary>
    public TimeSpan MaxDelay { get; set; } = TimeSpan.FromSeconds(30);

    internal void Validate()
    {
        if (MaxRetries < 0 || MaxRetries > 10)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxRetries), MaxRetries, "SSOJet: MaxRetries must be between 0 and 10.");
        }

        if (MinDelay < TimeSpan.Zero || MaxDelay < MinDelay)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxDelay), MaxDelay, "SSOJet: need 0 <= MinDelay <= MaxDelay.");
        }
    }
}
