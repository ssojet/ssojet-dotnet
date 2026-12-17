using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SSOJet.Webhooks;

/// <summary>
/// Verifies SSOJet webhook deliveries, signed with the Standard Webhooks scheme
/// (https://www.standardwebhooks.com).
/// </summary>
/// <remarks>
/// <para>
/// Headers: <c>webhook-id</c> (the event ID), <c>webhook-timestamp</c> (Unix seconds) and
/// <c>webhook-signature</c> (<c>v1,&lt;base64 HMAC-SHA256&gt;</c>, space-separated when several).
/// The signed content is <c>id.timestamp.body</c>, keyed with the UTF-8 bytes of the signing secret
/// exactly as the dashboard shows it. Signatures are compared in constant time and timestamps
/// outside the tolerance window are refused, so a captured delivery cannot be replayed later.
/// </para>
/// <para>Pass the raw request body, before any JSON parsing: re-encoded JSON does not match the signature.</para>
/// </remarks>
public sealed class WebhookVerifier
{
    /// <summary>The <c>webhook-id</c> header.</summary>
    public const string IdHeader = "webhook-id";

    /// <summary>The <c>webhook-timestamp</c> header.</summary>
    public const string TimestampHeader = "webhook-timestamp";

    /// <summary>The <c>webhook-signature</c> header.</summary>
    public const string SignatureHeader = "webhook-signature";

    /// <summary>How far a delivery's timestamp may be from now, in either direction, by default.</summary>
    public static readonly TimeSpan DefaultTolerance = TimeSpan.FromMinutes(5);

    private readonly byte[] _key;
    private readonly TimeSpan _tolerance;
    private readonly TimeProvider _time;

    /// <summary>Creates a verifier for one endpoint's signing secret.</summary>
    /// <param name="secret">The endpoint's signing secret.</param>
    /// <param name="tolerance">Allowed clock difference; default <see cref="DefaultTolerance"/>.</param>
    /// <param name="timeProvider">The clock; default the system clock.</param>
    public WebhookVerifier(string secret, TimeSpan? tolerance = null, TimeProvider? timeProvider = null)
    {
        if (string.IsNullOrEmpty(secret))
        {
            throw new ArgumentException("SSOJet: the webhook signing secret is empty.", nameof(secret));
        }

        if (tolerance is { } t && t <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance), "SSOJet: the tolerance must be positive.");
        }

        _key = Encoding.UTF8.GetBytes(secret);
        _tolerance = tolerance ?? DefaultTolerance;
        _time = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Checks a delivery's signature and timestamp and returns its event.</summary>
    /// <param name="payload">The raw request body.</param>
    /// <param name="webhookId">The <c>webhook-id</c> header.</param>
    /// <param name="webhookTimestamp">The <c>webhook-timestamp</c> header.</param>
    /// <param name="webhookSignature">The <c>webhook-signature</c> header.</param>
    /// <exception cref="WebhookVerificationException">The delivery is not authentic, too old or malformed.</exception>
    public WebhookEvent Verify(ReadOnlySpan<byte> payload, string? webhookId, string? webhookTimestamp, string? webhookSignature)
    {
        if (string.IsNullOrEmpty(webhookId) || string.IsNullOrEmpty(webhookTimestamp) || string.IsNullOrEmpty(webhookSignature))
        {
            throw new WebhookVerificationException(WebhookVerificationFailure.MissingHeaders,
                "SSOJet webhook: missing webhook-id, webhook-timestamp or webhook-signature header.");
        }

        if (webhookTimestamp.Length > 15 || !webhookTimestamp.All(char.IsAsciiDigit) ||
            !long.TryParse(webhookTimestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
        {
            throw new WebhookVerificationException(WebhookVerificationFailure.InvalidTimestamp,
                "SSOJet webhook: webhook-timestamp is not a Unix time.");
        }

        DateTimeOffset at;
        try
        {
            at = DateTimeOffset.FromUnixTimeSeconds(seconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new WebhookVerificationException(WebhookVerificationFailure.InvalidTimestamp,
                "SSOJet webhook: webhook-timestamp is not a Unix time.");
        }

        var now = _time.GetUtcNow();
        if (now - at > _tolerance)
        {
            throw new WebhookVerificationException(WebhookVerificationFailure.TimestampTooOld, "SSOJet webhook: the timestamp is too old.");
        }

        if (at - now > _tolerance)
        {
            throw new WebhookVerificationException(WebhookVerificationFailure.TimestampTooNew,
                "SSOJet webhook: the timestamp is too far in the future.");
        }

        Span<byte> expected = stackalloc byte[HMACSHA256.HashSizeInBytes];
        Compute(_key, webhookId, webhookTimestamp, payload, expected);

        var matched = false;
        Span<byte> candidate = stackalloc byte[HMACSHA256.HashSizeInBytes];
        foreach (var part in webhookSignature.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var comma = part.IndexOf(',', StringComparison.Ordinal);
            if (comma < 0 || part.AsSpan(0, comma) is not "v1")
            {
                continue; // other versions are ignored
            }

            var value = part.AsSpan(comma + 1);
            if (Convert.TryFromBase64Chars(value, candidate, out var written) && written == candidate.Length &&
                Convert.ToBase64String(candidate).AsSpan().SequenceEqual(value))
            {
                // Bitwise OR, not short-circuit: every candidate is compared.
                matched |= CryptographicOperations.FixedTimeEquals(candidate, expected);
            }
        }

        CryptographicOperations.ZeroMemory(expected);
        if (!matched)
        {
            throw new WebhookVerificationException(WebhookVerificationFailure.InvalidSignature, "SSOJet webhook: no matching signature.");
        }

        return Parse(payload, webhookId, at);
    }

    /// <summary>Like <see cref="Verify"/>, without throwing.</summary>
    /// <returns>True and the event when the delivery is authentic.</returns>
    public bool TryVerify(ReadOnlySpan<byte> payload, string? webhookId, string? webhookTimestamp, string? webhookSignature, out WebhookEvent? webhookEvent)
    {
        try
        {
            webhookEvent = Verify(payload, webhookId, webhookTimestamp, webhookSignature);
            return true;
        }
        catch (WebhookVerificationException)
        {
            webhookEvent = null;
            return false;
        }
    }

    /// <summary>
    /// Returns the <c>webhook-signature</c> header value for a delivery: useful to test your own
    /// webhook handler.
    /// </summary>
    public static string Sign(string secret, string webhookId, DateTimeOffset timestamp, ReadOnlySpan<byte> payload)
    {
        ArgumentException.ThrowIfNullOrEmpty(secret);
        ArgumentException.ThrowIfNullOrEmpty(webhookId);
        Span<byte> mac = stackalloc byte[HMACSHA256.HashSizeInBytes];
        Compute(Encoding.UTF8.GetBytes(secret), webhookId,
            timestamp.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), payload, mac);
        return "v1," + Convert.ToBase64String(mac);
    }

    private static void Compute(byte[] key, string id, string timestamp, ReadOnlySpan<byte> payload, Span<byte> destination)
    {
        using var hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, key);
        hmac.AppendData(Encoding.UTF8.GetBytes(id));
        hmac.AppendData("."u8);
        hmac.AppendData(Encoding.UTF8.GetBytes(timestamp));
        hmac.AppendData("."u8);
        hmac.AppendData(payload);
        hmac.GetHashAndReset(destination);
    }

    private static WebhookEvent Parse(ReadOnlySpan<byte> payload, string id, DateTimeOffset at)
    {
        try
        {
            var reader = new Utf8JsonReader(payload);
            using var doc = JsonDocument.ParseValue(ref reader);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException();
            }

            DateTimeOffset? createdAt = null;
            if (root.TryGetProperty("created_at", out var c) && c.ValueKind == JsonValueKind.String && c.TryGetDateTimeOffset(out var parsed))
            {
                createdAt = parsed;
            }

            return new WebhookEvent
            {
                Id = id,
                Timestamp = at,
                Type = root.TryGetProperty("event", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString()! : string.Empty,
                EventId = root.TryGetProperty("event_id", out var ei) && ei.ValueKind == JsonValueKind.String ? ei.GetString() : null,
                Data = root.TryGetProperty("data", out var d) ? d.Clone() : default,
                CreatedAt = createdAt,
            };
        }
        catch (JsonException ex)
        {
            throw new WebhookVerificationException(WebhookVerificationFailure.InvalidPayload, "SSOJet webhook: the payload is not a valid event.", ex);
        }
    }
}
