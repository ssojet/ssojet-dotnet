using Microsoft.AspNetCore.Http;
using SSOJet.Webhooks;

namespace SSOJet.AspNetCore;

/// <summary>Verifies SSOJet webhook deliveries received by ASP.NET Core.</summary>
public static class HttpRequestWebhookExtensions
{
    /// <summary>The largest body read, by default: 1 MiB.</summary>
    public const int DefaultMaxBodyBytes = 1024 * 1024;

    /// <summary>
    /// Reads the raw body of <paramref name="request"/> and verifies it with
    /// <paramref name="verifier"/>. Answer HTTP 400 when it throws.
    /// </summary>
    /// <exception cref="WebhookVerificationException">The delivery is not authentic, too old, too large or malformed.</exception>
    public static async Task<WebhookEvent> VerifySSOJetWebhookAsync(
        this HttpRequest request, WebhookVerifier verifier, int maxBodyBytes = DefaultMaxBodyBytes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(verifier);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBodyBytes);

        if (request.ContentLength > maxBodyBytes)
        {
            throw new WebhookVerificationException(WebhookVerificationFailure.InvalidPayload, "SSOJet webhook: the body is too large.");
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > maxBodyBytes)
            {
                throw new WebhookVerificationException(WebhookVerificationFailure.InvalidPayload, "SSOJet webhook: the body is too large.");
            }

            buffer.Write(chunk, 0, read);
        }

        return verifier.Verify(
            buffer.GetBuffer().AsSpan(0, (int)buffer.Length),
            request.Headers[WebhookVerifier.IdHeader].ToString(),
            request.Headers[WebhookVerifier.TimestampHeader].ToString(),
            request.Headers[WebhookVerifier.SignatureHeader].ToString());
    }
}
