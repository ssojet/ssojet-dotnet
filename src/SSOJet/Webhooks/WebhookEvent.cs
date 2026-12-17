using System.Text.Json;

namespace SSOJet.Webhooks;

/// <summary>A verified webhook delivery.</summary>
public sealed record WebhookEvent
{
    /// <summary>The <c>webhook-id</c> header: unique per event, stable across retries. Use it to ignore duplicates.</summary>
    public required string Id { get; init; }

    /// <summary>The signed <c>webhook-timestamp</c>.</summary>
    public required DateTimeOffset Timestamp { get; init; }

    /// <summary>The event name, for example <c>user.created</c>.</summary>
    public required string Type { get; init; }

    /// <summary>The event's ID in the body.</summary>
    public string? EventId { get; init; }

    /// <summary>The event's object; deserialize it into your own type.</summary>
    public JsonElement Data { get; init; }

    /// <summary>When the event happened.</summary>
    public DateTimeOffset? CreatedAt { get; init; }
}

/// <summary>Why a delivery was refused.</summary>
public enum WebhookVerificationFailure
{
    /// <summary>A Standard Webhooks header is missing.</summary>
    MissingHeaders,

    /// <summary><c>webhook-timestamp</c> is not a Unix time.</summary>
    InvalidTimestamp,

    /// <summary>The timestamp is older than the tolerance.</summary>
    TimestampTooOld,

    /// <summary>The timestamp is further in the future than the tolerance.</summary>
    TimestampTooNew,

    /// <summary>No <c>v1</c> signature matches.</summary>
    InvalidSignature,

    /// <summary>The signature matches but the body is not an event.</summary>
    InvalidPayload,
}

/// <summary>A webhook delivery was refused. Answer HTTP 400 and do not process it.</summary>
public sealed class WebhookVerificationException : SSOJetException
{
    /// <summary>Creates the exception.</summary>
    public WebhookVerificationException(WebhookVerificationFailure failure, string message)
        : base(message) => Failure = failure;

    /// <summary>Creates the exception.</summary>
    public WebhookVerificationException(WebhookVerificationFailure failure, string message, Exception innerException)
        : base(message, innerException) => Failure = failure;

    /// <summary>Creates the exception.</summary>
    public WebhookVerificationException()
    {
    }

    /// <summary>Creates the exception.</summary>
    public WebhookVerificationException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    public WebhookVerificationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Why the delivery was refused.</summary>
    public WebhookVerificationFailure Failure { get; }
}
