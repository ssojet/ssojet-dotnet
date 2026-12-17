using System.Collections.Concurrent;
using System.Net;
using System.Text;
using SSOJet.Management;

namespace SSOJet.Tests;

public sealed record RecordedRequest(HttpMethod Method, Uri Uri, string? ContentType, string? Body, string? Authorization, string? UserAgent);

/// <summary>An in-process API: answers the token endpoint and routes everything else to a handler.</summary>
public sealed class FakeApi : HttpMessageHandler
{
    public ConcurrentQueue<RecordedRequest> Requests { get; } = new();

    public int TokenRequests;

    public Func<RecordedRequest, HttpResponseMessage> Handler { get; set; } = _ => Json(HttpStatusCode.OK, "{}");

    public Func<int, HttpResponseMessage> TokenHandler { get; set; } =
        n => Json(HttpStatusCode.OK, $$"""{"access_token":"tok{{n}}","expires_in":3600,"token_type":"Bearer"}""");

    public TimeSpan TokenDelay { get; set; }

    public IEnumerable<RecordedRequest> ApiRequests => Requests.Where(r => !r.Uri.AbsolutePath.EndsWith("/oauth2/token", StringComparison.Ordinal));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var rec = new RecordedRequest(
            request.Method,
            request.RequestUri!,
            request.Content?.Headers.ContentType?.ToString(),
            body,
            request.Headers.Authorization?.ToString(),
            request.Headers.UserAgent.ToString());
        Requests.Enqueue(rec);
        if (request.RequestUri!.AbsolutePath.EndsWith("/oauth2/token", StringComparison.Ordinal))
        {
            var n = Interlocked.Increment(ref TokenRequests);
            if (TokenDelay > TimeSpan.Zero)
            {
                await Task.Delay(TokenDelay, cancellationToken);
            }

            return TokenHandler(n);
        }

        return Handler(rec);
    }

    public static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    public SSOJetManagementClient Client(int maxRetries = 0, TimeProvider? time = null, List<TimeSpan>? delays = null)
    {
        var http = new HttpClient(this, disposeHandler: false);
        var client = new SSOJetManagementClient(() => http, new SSOJetManagementOptions
        {
            ClientId = "cid",
            ClientSecret = "super-secret-value",
            BaseUrl = new Uri("https://api.test/api/v1"),
            Retry = new RetryOptions { MaxRetries = maxRetries, MinDelay = TimeSpan.FromMilliseconds(100), MaxDelay = TimeSpan.FromSeconds(2) },
        }, time ?? TimeProvider.System);
        client.Transport.Delay = (d, ct) =>
        {
            delays?.Add(d);
            return Task.CompletedTask;
        };
        return client;
    }
}

public sealed class ManualTime(DateTimeOffset start) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = start;

    public override DateTimeOffset GetUtcNow() => Now;
}
