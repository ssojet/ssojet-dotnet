using System.Text.Json.Serialization;

namespace SSOJet.Management;

/// <summary>A webhook endpoint subscribed to events.</summary>
public sealed record Webhook
{
    /// <summary>The webhook ID.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The endpoint URL.</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>The subscribed events.</summary>
    public IReadOnlyList<string>? Events { get; init; }

    /// <summary>The status.</summary>
    public string? Status { get; init; }

    /// <summary>Whether deliveries are sent.</summary>
    public bool IsActive { get; init; }

    /// <summary>The signing secret (see <see cref="Webhooks.WebhookVerifier"/>). Keep it secret.</summary>
    public string? Secret { get; init; }

    /// <summary>When the webhook was created.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>When the webhook last changed.</summary>
    [JsonConverter(typeof(LenientDateTimeOffsetConverter))]
    public DateTimeOffset? UpdatedAt { get; init; }

    /// <summary>Redacts the secret.</summary>
    public override string ToString() => $"Webhook {{ Id = {Id}, Url = {Url}, IsActive = {IsActive} }}";
}

/// <summary>Describes a new webhook endpoint.</summary>
public sealed record CreateWebhookRequest
{
    /// <summary>The endpoint URL. Required.</summary>
    public required string Url { get; init; }

    /// <summary>The events to subscribe to.</summary>
    public IReadOnlyList<string> Events { get; init; } = [];

    /// <summary>Whether deliveries are sent. Default true.</summary>
    public bool IsActive { get; init; } = true;

    /// <summary>The signing secret; null lets SSOJet generate one.</summary>
    [JsonPropertyName("secret_key")]
    public string? Secret { get; init; }
}

/// <summary>Replaces a webhook's settings. <see cref="Url"/> and <see cref="Events"/> are required by the API.</summary>
public sealed record UpdateWebhookRequest
{
    /// <summary>The endpoint URL.</summary>
    public required string Url { get; init; }

    /// <summary>The subscribed events.</summary>
    public IReadOnlyList<string> Events { get; init; } = [];

    /// <summary>For example <c>active</c> or <c>inactive</c>; null leaves it unchanged.</summary>
    public string? Status { get; init; }

    /// <summary>Replaces the signing secret when set.</summary>
    [JsonPropertyName("secret_key")]
    public string? Secret { get; init; }
}

/// <summary>Reports one test delivery.</summary>
public sealed record WebhookTestResult
{
    /// <summary>True when the endpoint answered 2xx.</summary>
    public bool Success { get; init; }

    /// <summary>The event sent.</summary>
    public string? Event { get; init; }

    /// <summary>The event ID.</summary>
    public string? EventId { get; init; }

    /// <summary>The endpoint's HTTP status.</summary>
    public int StatusCode { get; init; }

    /// <summary>The delivery status.</summary>
    public string? Status { get; init; }

    /// <summary>The endpoint's response body.</summary>
    public string? ResponseBody { get; init; }

    /// <summary>The delivery time in milliseconds.</summary>
    public long DurationMs { get; init; }

    /// <summary>Set when no answer arrived at all.</summary>
    public string? Error { get; init; }
}
