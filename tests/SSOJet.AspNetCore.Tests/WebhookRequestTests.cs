using System.Text;
using Microsoft.AspNetCore.Http;
using SSOJet.Webhooks;

namespace SSOJet.AspNetCore.Tests;

public class WebhookRequestTests
{
    private const string Body = """{"event":"user.created","event_id":"evt_01","data":{"test":true},"created_at":"2023-11-14T22:13:20Z"}""";

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static readonly WebhookVerifier s_verifier = new("test_secret_123", timeProvider: new FixedTime(DateTimeOffset.FromUnixTimeSeconds(1700000000)));

    private static DefaultHttpContext Request(string body, string signature = "v1,IA9oKfY9RE9LYwwleXj32iVDqy3dkIcJLaPrk2nyH4I=", bool setLength = true)
    {
        var ctx = new DefaultHttpContext();
        var bytes = Encoding.UTF8.GetBytes(body);
        ctx.Request.Body = new MemoryStream(bytes);
        if (setLength)
        {
            ctx.Request.ContentLength = bytes.Length;
        }

        ctx.Request.Headers["webhook-id"] = "evt_01";
        ctx.Request.Headers["webhook-timestamp"] = "1700000000";
        ctx.Request.Headers["webhook-signature"] = signature;
        return ctx;
    }

    [Fact]
    public async Task Verifies_the_raw_body()
    {
        var e = await Request(Body).Request.VerifySSOJetWebhookAsync(s_verifier, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("user.created", e.Type);
    }

    [Fact]
    public async Task Rejects_a_tampered_body()
    {
        var ex = await Assert.ThrowsAsync<WebhookVerificationException>(() => Request(Body.Replace("true", "false", StringComparison.Ordinal)).Request.VerifySSOJetWebhookAsync(s_verifier, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(WebhookVerificationFailure.InvalidSignature, ex.Failure);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Rejects_oversized_bodies(bool setLength)
    {
        var ex = await Assert.ThrowsAsync<WebhookVerificationException>(() => Request(Body, setLength: setLength).Request.VerifySSOJetWebhookAsync(s_verifier, maxBodyBytes: 10, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains("too large", ex.Message);
    }

    [Fact]
    public async Task Validates_arguments()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => ((HttpRequest)null!).VerifySSOJetWebhookAsync(s_verifier, cancellationToken: TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Request(Body).Request.VerifySSOJetWebhookAsync(null!, cancellationToken: TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Request(Body).Request.VerifySSOJetWebhookAsync(s_verifier, 0, TestContext.Current.CancellationToken));
    }
}
