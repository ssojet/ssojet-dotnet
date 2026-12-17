using System.Text;
using SSOJet.Webhooks;

namespace SSOJet.Tests;

public class WebhookVerifierTests
{
    private const string Secret = "test_secret_123";
    private const string Id = "evt_01";
    private const string Timestamp = "1700000000";
    private const string Body = """{"event":"user.created","event_id":"evt_01","data":{"test":true},"created_at":"2023-11-14T22:13:20Z"}""";
    private const string Signature = "v1,IA9oKfY9RE9LYwwleXj32iVDqy3dkIcJLaPrk2nyH4I=";

    private static readonly ManualTime s_at = new(DateTimeOffset.FromUnixTimeSeconds(1700000000));

    private static WebhookVerifier Verifier(string secret = Secret) => new(secret, timeProvider: s_at);

    private static byte[] Bytes(string s) => Encoding.UTF8.GetBytes(s);

    [Fact]
    public void Known_answer_vector_verifies()
    {
        var e = Verifier().Verify(Bytes(Body), Id, Timestamp, Signature);
        Assert.Equal("user.created", e.Type);
        Assert.Equal("evt_01", e.Id);
        Assert.Equal("evt_01", e.EventId);
        Assert.True(e.Data.GetProperty("test").GetBoolean());
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000), e.Timestamp);
        Assert.Equal(new DateTimeOffset(2023, 11, 14, 22, 13, 20, TimeSpan.Zero), e.CreatedAt);
    }

    [Fact]
    public void Sign_reproduces_the_vector()
    {
        Assert.Equal(Signature, WebhookVerifier.Sign(Secret, Id, DateTimeOffset.FromUnixTimeSeconds(1700000000), Bytes(Body)));
    }

    [Theory]
    [InlineData(Body + " ", Id, Timestamp, Signature)]
    [InlineData("""{"event":"user.deleted","event_id":"evt_01","data":{"test":true},"created_at":"2023-11-14T22:13:20Z"}""", Id, Timestamp, Signature)]
    [InlineData(Body, "evt_02", Timestamp, Signature)]
    [InlineData(Body, Id, Timestamp, "v1,IA9oKfY9RE9LYwwleXj32iVDqy3dkIcJLaPrk2nyH4A=")]
    [InlineData(Body, Id, Timestamp, "v2,IA9oKfY9RE9LYwwleXj32iVDqy3dkIcJLaPrk2nyH4I=")]
    [InlineData(Body, Id, Timestamp, "IA9oKfY9RE9LYwwleXj32iVDqy3dkIcJLaPrk2nyH4I=")]
    [InlineData(Body, Id, Timestamp, "v1,not-base64!")]
    [InlineData(Body, Id, Timestamp, "v1,IA9oKfY9RE9LYwwleXj32iVDqy3dkIcJLaPrk2nyH4I")]
    [InlineData(Body, Id, Timestamp, "v1,IA9o")]
    [InlineData(Body, Id, Timestamp, "v1,")]
    public void Tampering_is_rejected(string body, string id, string timestamp, string signature)
    {
        var ex = Assert.Throws<WebhookVerificationException>(() => Verifier().Verify(Bytes(body), id, timestamp, signature));
        Assert.Equal(WebhookVerificationFailure.InvalidSignature, ex.Failure);
    }

    [Fact]
    public void Wrong_secret_is_rejected()
    {
        var ex = Assert.Throws<WebhookVerificationException>(() => Verifier("other").Verify(Bytes(Body), Id, Timestamp, Signature));
        Assert.Equal(WebhookVerificationFailure.InvalidSignature, ex.Failure);
    }

    [Fact]
    public void Any_matching_v1_signature_is_accepted()
    {
        var header = "v2,abc v1,AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA= " + Signature;
        Assert.Equal("user.created", Verifier().Verify(Bytes(Body), Id, Timestamp, header).Type);
    }

    [Theory]
    [InlineData(-301, WebhookVerificationFailure.TimestampTooOld)]
    [InlineData(301, WebhookVerificationFailure.TimestampTooNew)]
    public void Timestamps_outside_the_tolerance_are_rejected(int offsetSeconds, WebhookVerificationFailure failure)
    {
        var at = DateTimeOffset.FromUnixTimeSeconds(1700000000 + offsetSeconds);
        var sig = WebhookVerifier.Sign(Secret, Id, at, Bytes(Body));
        var ex = Assert.Throws<WebhookVerificationException>(() =>
            Verifier().Verify(Bytes(Body), Id, at.ToUnixTimeSeconds().ToString(), sig));
        Assert.Equal(failure, ex.Failure);
    }

    [Theory]
    [InlineData(-300)]
    [InlineData(300)]
    public void Timestamps_at_the_tolerance_edge_are_accepted(int offsetSeconds)
    {
        var at = DateTimeOffset.FromUnixTimeSeconds(1700000000 + offsetSeconds);
        var sig = WebhookVerifier.Sign(Secret, Id, at, Bytes(Body));
        Verifier().Verify(Bytes(Body), Id, at.ToUnixTimeSeconds().ToString(), sig);
    }

    [Fact]
    public void Custom_tolerance_is_applied()
    {
        var v = new WebhookVerifier(Secret, TimeSpan.FromSeconds(10), new ManualTime(DateTimeOffset.FromUnixTimeSeconds(1700000011)));
        Assert.Throws<WebhookVerificationException>(() => v.Verify(Bytes(Body), Id, Timestamp, Signature));
    }

    [Theory]
    [InlineData(null, Timestamp, Signature)]
    [InlineData(Id, null, Signature)]
    [InlineData(Id, Timestamp, null)]
    [InlineData("", Timestamp, Signature)]
    public void Missing_headers_are_rejected(string? id, string? timestamp, string? signature)
    {
        var ex = Assert.Throws<WebhookVerificationException>(() => Verifier().Verify(Bytes(Body), id, timestamp, signature));
        Assert.Equal(WebhookVerificationFailure.MissingHeaders, ex.Failure);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-1700000000")]
    [InlineData("1700000000.5")]
    [InlineData(" 1700000000")]
    [InlineData("99999999999999")]
    [InlineData("1234567890123456789")]
    public void Invalid_timestamps_are_rejected(string timestamp)
    {
        var ex = Assert.Throws<WebhookVerificationException>(() => Verifier().Verify(Bytes(Body), Id, timestamp, Signature));
        Assert.Contains(ex.Failure, new[] { WebhookVerificationFailure.InvalidTimestamp, WebhookVerificationFailure.TimestampTooNew });
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    public void Signed_but_invalid_payloads_are_rejected(string body)
    {
        var sig = WebhookVerifier.Sign(Secret, Id, s_at.Now, Bytes(body));
        var ex = Assert.Throws<WebhookVerificationException>(() => Verifier().Verify(Bytes(body), Id, Timestamp, sig));
        Assert.Equal(WebhookVerificationFailure.InvalidPayload, ex.Failure);
    }

    [Fact]
    public void Minimal_payload_is_accepted()
    {
        var body = """{"created_at":5}""";
        var sig = WebhookVerifier.Sign(Secret, Id, s_at.Now, Bytes(body));
        var e = Verifier().Verify(Bytes(body), Id, Timestamp, sig);
        Assert.Equal(string.Empty, e.Type);
        Assert.Null(e.EventId);
        Assert.Null(e.CreatedAt);
    }

    [Fact]
    public void TryVerify_reports_without_throwing()
    {
        Assert.True(Verifier().TryVerify(Bytes(Body), Id, Timestamp, Signature, out var ok));
        Assert.NotNull(ok);
        Assert.False(Verifier().TryVerify(Bytes(Body + "x"), Id, Timestamp, Signature, out var bad));
        Assert.Null(bad);
    }

    [Fact]
    public void Constructor_and_sign_validate_arguments()
    {
        Assert.Throws<ArgumentException>(() => new WebhookVerifier(""));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WebhookVerifier(Secret, TimeSpan.Zero));
        Assert.Throws<ArgumentException>(() => WebhookVerifier.Sign("", Id, s_at.Now, []));
        Assert.Throws<ArgumentException>(() => WebhookVerifier.Sign(Secret, "", s_at.Now, []));
        Assert.NotNull(new WebhookVerifier(Secret));
    }

    [Fact]
    public void Exception_constructors()
    {
        Assert.NotNull(new WebhookVerificationException());
        Assert.Equal("m", new WebhookVerificationException("m").Message);
        Assert.NotNull(new WebhookVerificationException("m", new InvalidOperationException()).InnerException);
    }
}
